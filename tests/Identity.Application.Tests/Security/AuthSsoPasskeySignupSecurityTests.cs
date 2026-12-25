using System.Net;
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.Commands.OAuthApplication;
using Identity.Application.Commands.Passkey;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Queries.GetOidcProfileClaims;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Domain.ValueObjects;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using OpenIddict.Abstractions;
using OtpNet;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression unit tests for Wave-2 Identity security remediations across OIDC/SAML role
/// isolation, 2FA backup codes, passkeys, signup tokens, SSRF, OAuth/SAML SP guards,
/// user/admin refresh & password resets, and device registration ownership.
/// </summary>
public sealed class AuthSsoPasskeySignupSecurityTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.notFound");
        return l;
    }

    [Fact]
    public async Task ExternalAdminSessionService_ShouldRejectUnactivatedAdmin_AndDeactivatedTenant()
    {
        var adminRepo = Substitute.For<IUserRepository>();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        var unactivatedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "unactivated",
            IsActive = true,
            IsAccountActivated = false,
        };
        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(unactivatedAdmin);

        var service = new ExternalAdminSessionService(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>(),
            CreateLocalizer()
        );

        var res1 = await service.CompleteLoginAsync(
            adminId,
            "oidc",
            false,
            false,
            false,
            "127.0.0.1"
        );
        res1.IsSuccess.Should().BeFalse();

        var deactivatedTenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "admin",
            IsActive = true,
            IsAccountActivated = true,
            TenantId = tenantId,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "T1",
                Name = "T1",
                IsActive = false,
            },
        };
        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(deactivatedTenantAdmin);

        var res2 = await service.CompleteLoginAsync(
            adminId,
            "oidc",
            false,
            false,
            false,
            "127.0.0.1"
        );
        res2.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task ProcessOidcCallback_ShouldEnforceRoleIsolation_AndUser2FAAndTenantClaim()
    {
        var oidcClient = Substitute.For<IOidcClientService>();
        var externalLogins = Substitute.For<IExternalLoginRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var adminSession = Substitute.For<IExternalAdminSessionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var cache = Substitute.For<ICacheService>();
        var twoFactorTickets = Substitute.For<ITwoFactorPendingTicketService>();
        var providerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        idEnc.TryDecrypt("enc-idp").Returns(providerId);
        externalLogins
            .ListByIdentityProviderAndKeyAsync(providerId, "sub-1", Arg.Any<CancellationToken>())
            .Returns(
                new List<ExternalLogin>
                {
                    new() { Id = Guid.NewGuid(), UserId = adminId },
                }
            );

        // User-only IdP rejects linked admin
        oidcClient
            .HandleCallbackAsync(providerId, "c", "s", "https://cb", Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-1",
                    Email = "a@t.test",
                    ProviderName = "idp",
                    IdentityProviderId = providerId,
                    TenantId = tenantId,
                    EmailVerified = true,
                    EnabledForAdmins = false,
                    EnabledForCustomerAccounts = true,
                }
            );

        var handler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            externalLogins,
            adminRepo,
            userRepo,
            refreshRepo,
            jwtService,
            adminSession,
            uow,
            idEnc,
            cache,
            CreateLocalizer(),
            Substitute.For<ITenantDomainRepository>(),
            twoFactorTickets
        );

        var adminBlocked = await handler.Handle(
            new ProcessOidcCallbackCommand("enc-idp", "c", null, "s", "https://cb", "127.0.0.1"),
            CancellationToken.None
        );
        adminBlocked.IsSuccess.Should().BeFalse();

        // User with 2FA enabled receives TwoFactorPendingToken instead of JWT
        externalLogins
            .ListByIdentityProviderAndKeyAsync(providerId, "sub-user", Arg.Any<CancellationToken>())
            .Returns(
                new List<ExternalLogin>
                {
                    new() { Id = Guid.NewGuid(), CustomerAccountId = userId },
                }
            );
        oidcClient
            .HandleCallbackAsync(providerId, "c2", "s2", "https://cb", Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    Subject = "sub-user",
                    Email = "u@t.test",
                    ProviderName = "idp",
                    IdentityProviderId = providerId,
                    TenantId = tenantId,
                    EmailVerified = true,
                    EnabledForAdmins = false,
                    EnabledForCustomerAccounts = true,
                }
            );
        userRepo
            .GetByIdTrackedWithTenantAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Username = "user1",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                    IsTwoFactorEnabled = true,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "T",
                        Name = "T",
                        IsActive = true,
                    },
                }
            );
        twoFactorTickets
            .IssueForCustomerAccountAsync(userId, "oidc", false, Arg.Any<CancellationToken>())
            .Returns("2fa-pending-user");

        var user2fa = await handler.Handle(
            new ProcessOidcCallbackCommand("enc-idp", "c2", null, "s2", "https://cb", "127.0.0.1"),
            CancellationToken.None
        );
        user2fa.IsSuccess.Should().BeTrue();
        user2fa.Value.Requires2FA.Should().BeTrue();
        user2fa.Value.TwoFactorPendingToken.Should().Be("2fa-pending-user");
        user2fa.Value.AccessToken.Should().BeNull();
    }

    [Fact]
    public async Task AuthenticateExternalSaml_ShouldEnforceRoleIsolation_AndPassTenantIdToUserJwt()
    {
        var extLogins = Substitute.For<IExternalLoginRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwt = Substitute.For<IJwtService>();
        var adminSession = Substitute.For<IExternalAdminSessionService>();
        var tickets = Substitute.For<ITwoFactorPendingTicketService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var idpRepo = Substitute.For<IIdentityProviderRepository>();

        var providerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var provider = new IdentityProvider
        {
            Id = providerId,
            TenantId = tenantId,
            Slug = "saml-1",
            Name = "SAML",
            Protocol = "saml",
            IsActive = true,
            EnabledForAdmins = false,
            EnabledForCustomerAccounts = true,
        };
        idpRepo.GetByIdAsync(providerId, Arg.Any<CancellationToken>()).Returns(provider);
        extLogins
            .ListByIdentityProviderAndKeyAsync(providerId, "user-sub", Arg.Any<CancellationToken>())
            .Returns(
                new List<ExternalLogin>
                {
                    new() { Id = Guid.NewGuid(), CustomerAccountId = userId },
                }
            );

        userRepo
            .GetByIdTrackedWithTenantAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Username = "u1",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "T",
                        Name = "T",
                        IsActive = true,
                    },
                }
            );
        jwt.GenerateCustomerAccountToken(userId, "u1", tenantId).Returns("jwt-with-tenant");
        jwt.GenerateRefreshToken().Returns("rt-1");

        var handler = new AuthenticateExternalSamlUserCommandHandler(
            extLogins,
            adminRepo,
            userRepo,
            refreshRepo,
            jwt,
            adminSession,
            tickets,
            uow,
            idpRepo,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new AuthenticateExternalSamlUserCommand(
                providerId,
                "user-sub",
                "u@t.test",
                "U",
                "1.1.1.1"
            ),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
        res.Value.AccessToken.Should().Be("jwt-with-tenant");
        jwt.Received(1).GenerateCustomerAccountToken(userId, "u1", tenantId);

        // User-only SAML IdP rejects linked admin
        extLogins
            .ListByIdentityProviderAndKeyAsync(providerId, "adm-sub", Arg.Any<CancellationToken>())
            .Returns(
                new List<ExternalLogin>
                {
                    new() { Id = Guid.NewGuid(), UserId = Guid.NewGuid() },
                }
            );
        var blocked = await handler.Handle(
            new AuthenticateExternalSamlUserCommand(
                providerId,
                "adm-sub",
                "a@t.test",
                "A",
                "1.1.1.1"
            ),
            CancellationToken.None
        );
        blocked.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task RegenerateBackupCodes_ShouldUseSha256BackupFormat_AndBlockTotpReplay()
    {
        var tfa = new TfaService();
        var setup = tfa.GenerateSetupInfo("admin@example.com");
        var totp = new Totp(Base32Encoding.ToBytes(setup.Secret));
        var code = totp.ComputeTotp();

        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "admin",
            IsTwoFactorEnabled = true,
            TwoFactorSecret = setup.Secret,
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var handler = new RegenerateBackupCodesCommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer()
        );

        var res1 = await handler.Handle(
            new RegenerateBackupCodesCommand(adminId, code),
            CancellationToken.None
        );
        res1.IsSuccess.Should().BeTrue();
        res1.Value.Count.Should().Be(10);
        admin.VerifyAndConsumeBackupCode(res1.Value[0], tfa.HashBackupCode).Should().BeTrue();
        adminRepo.Received(1).Update(admin);

        // Same TOTP code replayed in same window is rejected
        var replay = await handler.Handle(
            new RegenerateBackupCodesCommand(adminId, code),
            CancellationToken.None
        );
        replay.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyPasskeyAuth_ShouldEnforceTenantHealth_AndIssueTwoFactorPendingToken()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = "Y2hhbGxlbmdl",
            CeremonyType = "authentication",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            CredentialId = "Y3JlZC0x",
            PublicKey = "cHViLTE=",
            UserHandle = adminId.ToByteArray(),
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "passkey.admin",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "T",
                        Name = "T",
                        IsActive = true,
                        IsSuspended = false,
                    },
                }
            );

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo
            .GetByCredentialIdAsync("Y3JlZC0x", Arg.Any<CancellationToken>())
            .Returns(passkey);

        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        challengeRepo
            .ConsumeAtomicallyAsync(
                "Y2hhbGxlbmdl",
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var webAuthn = Substitute.For<IWebAuthnService>();
        webAuthn
            .VerifyAssertionAsync(
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<uint>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>()
            )
            .Returns((new byte[] { 1 }, 1u, (byte[]?)null));

        var tickets = Substitute.For<ITwoFactorPendingTicketService>();
        tickets
            .IssueAsync(adminId, "passkey", false, Arg.Any<CancellationToken>())
            .Returns("passkey-2fa-ticket");

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-t").Returns(tenantId);

        var handler = new VerifyPasskeyAuthenticationHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            passkeyRepo,
            challengeRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            webAuthn,
            Substitute.For<IJwtService>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IMapper>(),
            CreateLocalizer(),
            NullLogger<VerifyPasskeyAuthenticationHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            idEncryption: idEnc,
            twoFactorTickets: tickets
        );

        var clientDataB64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                "{\"type\":\"webauthn.get\",\"challenge\":\"Y2hhbGxlbmdl\",\"origin\":\"https://app.test\"}"
            )
        );
        var res = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                "Y3JlZC0x",
                "YXV0aA==",
                clientDataB64,
                "c2ln",
                null,
                "enc-t",
                null,
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.Requires2FA.Should().BeTrue();
        res.Value.TwoFactorPendingToken.Should().Be("passkey-2fa-ticket");
    }

    [Fact]
    public async Task RegisterTenantSelfService_ShouldBlockEmailVerificationTokenReplay()
    {
        const string secret = "signup-hmac-secret-at-least-32-chars-long";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = secret })
            .Build();

        var otpService = Substitute.For<IOtpService>();
        otpService
            .VerifyOtpAsync(
                "owner@t.test",
                "123456",
                OtpPurpose.SignupEmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));

        var otpHandler = new VerifySignupOtpCommandHandler(
            otpService,
            config,
            NullLogger<VerifySignupOtpCommandHandler>.Instance
        );
        var otpRes = await otpHandler.Handle(
            new VerifySignupOtpCommand("owner@t.test", "123456"),
            CancellationToken.None
        );
        otpRes.Value.VerificationToken.Should().NotBeNullOrWhiteSpace();

        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false); // already consumed

        var signupPwVal = Substitute.For<ITenantPasswordValidator>();
        signupPwVal
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        signupPwVal
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var handler = new RegisterTenantSelfServiceCommandHandler(
            Substitute.For<ITenantRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<IUserRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISignupSessionRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IPasswordHasher>(),
            signupPwVal,
            Substitute.For<IPasswordMutationService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IAuditService>(),
            config,
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            NullLogger<RegisterTenantSelfServiceCommandHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            cache
        );

        var res = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                null,
                "monthly",
                "USD",
                "Owner",
                "owner@t.test",
                "Pass@1234",
                true,
                false,
                otpRes.Value.VerificationToken!,
                "WS",
                "ws-slug",
                "owner",
                "US",
                "en",
                "UTC",
                null,
                "127.0.0.1",
                "free"
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task OidcAndSamlClients_ShouldBlockSsrfMetadataAndPlainHttpUrlsOutsideDev()
    {
        var idpId = Guid.NewGuid();
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo
            .GetByIdAsync(idpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = idpId,
                    Slug = "ssrf",
                    Name = "SSRF",
                    Protocol = "oidc",
                    IsActive = true,
                    ClientId = "cid",
                    Authority = "http://169.254.169.254/latest/meta-data",
                }
            );
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var oidcClient = new OidcClientService(
            idpRepo,
            new HttpClient(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IExternalAuthStateStore>(),
            redirectValidator,
            NullLogger<OidcClientService>.Instance,
            new IdpConnectionProbeOptions(AllowPrivateNetworks: false)
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            oidcClient.CreateChallengeAsync(idpId, "https://app.scripe.test/cb")
        );

        var samlIdpId = Guid.NewGuid();
        idpRepo
            .GetByIdAsync(samlIdpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = samlIdpId,
                    Slug = "saml-http",
                    Name = "SAML",
                    Protocol = "saml",
                    IsActive = true,
                    SamlIdpEntityId = "https://idp.test",
                    SamlSsoUrl = "http://idp.test/sso",
                    SamlCertificate =
                        "-----BEGIN CERTIFICATE-----\nINVALID\n-----END CERTIFICATE-----",
                }
            );

        var httpContextAccessor = Substitute.For<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(new Microsoft.AspNetCore.Http.DefaultHttpContext());

        var samlClient = new SamlClientService(
            httpContextAccessor,
            Substitute.For<IIdEncryptionService>(),
            idpRepo,
            Substitute.For<IExternalAuthStateStore>(),
            redirectValidator,
            Substitute.For<ITenantUrlResolver>(),
            new ConfigurationBuilder().Build(),
            NullLogger<SamlClientService>.Instance,
            new IdpConnectionProbeOptions(AllowPrivateNetworks: false)
        );

        var samlRes = await samlClient.CreateLoginRequestUrlAsync(samlIdpId);
        samlRes.IsSuccess.Should().BeFalse();
        samlRes.Error.Code.Should().Be("saml_sso_url_invalid");
    }

    [Fact]
    public async Task GetOidcProfileClaims_ShouldEnforceLockoutActivationAndActiveTenant()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();

        userRepo
            .GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Email = "u@t.test",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                    LockoutEnd = DateTime.UtcNow.AddMinutes(5),
                }
            );

        var handler = new GetOidcProfileClaimsQueryHandler(
            userRepo,
            adminRepo,
            CreateLocalizer(),
            tenantRepo
        );

        var locked = await handler.Handle(
            new GetOidcProfileClaimsQuery(userId, false, ["openid"]),
            CancellationToken.None
        );
        locked.IsSuccess.Should().BeFalse();

        userRepo
            .GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Email = "u@t.test",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(false);

        var suspended = await handler.Handle(
            new GetOidcProfileClaimsQuery(userId, false, ["openid"]),
            CancellationToken.None
        );
        suspended.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task OAuthApplicationHandlers_ShouldEnforceSamlEntityIdUniqueness_AndHttpsUris()
    {
        var repo = Substitute.For<IOAuthApplicationRepository>();
        repo.SamlSpEntityIdExistsAsync("https://sp.dup.test", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<CreateOAuthApplicationResult>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<CreateOAuthApplicationResult>>>>()(
                    ci.Arg<CancellationToken>()
                )
            );

        var handler = new CreateOAuthApplicationCommandHandler(
            Substitute.For<IOpenIddictApplicationManager>(),
            Substitute.For<IIdEncryptionService>(),
            currentUser,
            Substitute.For<ITenantQuotaService>(),
            repo,
            uow,
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings()),
            new ConfigurationBuilder().Build()
        );

        var unsafeUriRes = await handler.Handle(
            new CreateOAuthApplicationCommand(
                "Bad App",
                "oidc",
                null,
                null,
                null,
                "confidential",
                "[\"javascript:alert(1)\"]",
                null,
                null,
                null,
                true,
                true,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        unsafeUriRes.IsSuccess.Should().BeFalse();

        var dupSamlRes = await handler.Handle(
            new CreateOAuthApplicationCommand(
                "Dup SAML",
                "saml",
                "https://sp.dup.test",
                "https://sp.dup.test/acs",
                null,
                "confidential",
                "[]",
                "[]",
                null,
                null,
                true,
                true,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        dupSamlRes.IsSuccess.Should().BeFalse();
        dupSamlRes.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task RefreshUserLoginActivateForceChange_ShouldEnforceTenantAndAccountGates()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var rtRepo = Substitute.For<IRefreshTokenRepository>();
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();

        rtRepo
            .GetByTokenAsync("rt-user", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = userId,
                    Token = "rt-user",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddDays(1),
                }
            );
        userRepo
            .GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Username = "u1",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "T",
                        Name = "T",
                        IsActive = false,
                    },
                }
            );

        var refreshHandler = new RefreshTokenCommandHandler(
            rtRepo,
            Substitute.For<IUserRepository>(),
            userRepo,
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            tenantRepo
        );

        var refreshRes = await refreshHandler.Handle(
            new RefreshTokenCommand(
                "rt-user",
                null,
                null,
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );
        refreshRes.IsSuccess.Should().BeFalse();

        // CustomerAccountLoginCommandHandler rejects Tenant.IsActive == false
        userRepo
            .GetByUsernameOrEmailAsync("u1", Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccount
                {
                    Id = userId,
                    Username = "u1",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                    PasswordHash = "hash",
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "T",
                        Name = "T",
                        IsActive = false,
                    },
                }
            );
        var loginHandler = new CustomerAccountLoginCommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            CreateLocalizer()
        );

        var loginRes = await loginHandler.Handle(
            new CustomerAccountLoginCommand("u1", "Pass@123", null, "127.0.0.1"),
            CancellationToken.None
        );
        loginRes.IsSuccess.Should().BeFalse();

        // ActivateAccountCommandHandler nullifies unsafe ProfileImageUrl (javascript:, SVG data URI, external URL)
        var rawToken = "setup-tok";
        var tokHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "adm",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = false,
            AccountSetupTokenHash = tokHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(1),
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetBySetupTokenHashAsync(tokHash, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .TryConsumeSetupTokenAsync(
                admin.Id,
                tokHash,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var pwVal = Substitute.For<ITenantPasswordValidator>();
        pwVal
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var activatePolicySvc = Substitute.For<ISecurityPolicyService>();
        activatePolicySvc
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true));
        var activateUnitOfWork = Substitute.For<IIdentityUnitOfWork>();
        activateUnitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var activateMutationSvc = new PasswordMutationService(
            Substitute.For<IPasswordHasher>(),
            pwVal,
            activatePolicySvc,
            Substitute.For<IPasswordHistoryRepository>(),
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            activateUnitOfWork,
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ICurrentUser>(),
            CreateLocalizer(),
            NullLogger<PasswordMutationService>.Instance
        );
        var activateHandler = new ActivateAccountCommandHandler(
            adminRepo,
            activateMutationSvc,
            activateUnitOfWork,
            tenantRepository: tenantRepo
        );

        var actRes = await activateHandler.Handle(
            new ActivateAccountCommand(
                rawToken,
                "Pass@1234",
                "Pass@1234",
                ProfileImageUrl: "javascript:alert(1)"
            ),
            CancellationToken.None
        );
        actRes.Value.Success.Should().BeTrue();
        admin.ProfileImageUrl.Should().BeNull();
    }

    [Fact]
    public async Task PasswordResetUser2faAndDeviceHijack_ShouldEnforceAllSecurityControls()
    {
        // 1. ResetPasswordWithOtpCommandHandler calls MarkPasswordCredentialsUpdated(user) & validates password policy BEFORE burning OTP
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var otp = Substitute.For<IOtpService>();
        var resetOtpId = Guid.NewGuid();
        otp.PeekOtpAsync(
                "u@t.test",
                "123456",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, OtpId: resetOtpId));
        otp.ConsumeByIdAsync(
                resetOtpId,
                "u@t.test",
                OtpPurpose.PasswordReset,
                "123456",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var user = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Email = "u@t.test",
            Username = "u",
            TenantId = Guid.NewGuid(),
            IsActive = true,
        };
        userRepo
            .GetByEmailForPasswordResetAsync("u@t.test", null, Arg.Any<CancellationToken>())
            .Returns(user);
        var pwVal = Substitute.For<ITenantPasswordValidator>();
        pwVal
            .ValidateAsync("weak", user.TenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Error.Validation("weak_pw", "Weak")));
        pwVal
            .ValidateAsync(
                "weak",
                user.TenantId,
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Failure(Error.Validation("weak_pw", "Weak")));

        var resetPolicySvc = Substitute.For<ISecurityPolicyService>();
        resetPolicySvc
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 0, false));
        var resetUnitOfWork = Substitute.For<IIdentityUnitOfWork>();
        resetUnitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var resetMutationSvc = new PasswordMutationService(
            Substitute.For<IPasswordHasher>(),
            pwVal,
            resetPolicySvc,
            Substitute.For<IPasswordHistoryRepository>(),
            Substitute.For<IUserRepository>(),
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            resetUnitOfWork,
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ICurrentUser>(),
            CreateLocalizer(),
            NullLogger<PasswordMutationService>.Instance
        );

        var resetHandler = new ResetPasswordWithOtpCommandHandler(
            otp,
            userRepo,
            resetMutationSvc,
            resetUnitOfWork,
            CreateLocalizer()
        );

        var weakReset = await resetHandler.Handle(
            new ResetPasswordWithOtpCommand("u@t.test", "123456", "weak"),
            CancellationToken.None
        );
        weakReset.IsSuccess.Should().BeFalse();
        await otp.DidNotReceive()
            .ConsumeByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                OtpPurpose.PasswordReset,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
        pwVal
            .ValidateAsync("Strong@123", user.TenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        pwVal
            .ValidateAsync(
                "Strong@123",
                user.TenantId,
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        var okReset = await resetHandler.Handle(
            new ResetPasswordWithOtpCommand("u@t.test", "123456", "Strong@123"),
            CancellationToken.None
        );
        okReset.IsSuccess.Should().BeTrue();
        userRepo.Received(1).MarkPasswordCredentialsUpdated(user);

        // 2. ConfirmCustomerAccount2FACommandHandler records failed attempts and blocks TOTP replay
        var tfa = new TfaService();
        var setup = tfa.GenerateSetupInfo("u@t.test");
        var code = new Totp(Base32Encoding.ToBytes(setup.Secret)).ComputeTotp();
        user.TwoFactorSecret = setup.Secret;
        userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var confirm2Fa = new ConfirmCustomerAccount2FACommandHandler(
            userRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer()
        );

        var badCode = await confirm2Fa.Handle(
            new ConfirmCustomerAccount2FACommand(user.Id, "000000"),
            CancellationToken.None
        );
        badCode.IsSuccess.Should().BeFalse();
        user.FailedLoginAttempts.Should().Be(1);

        var goodCode = await confirm2Fa.Handle(
            new ConfirmCustomerAccount2FACommand(user.Id, code),
            CancellationToken.None
        );
        goodCode.IsSuccess.Should().BeTrue();

        var replayCode = await confirm2Fa.Handle(
            new ConfirmCustomerAccount2FACommand(user.Id, code),
            CancellationToken.None
        );
        replayCode.IsSuccess.Should().BeFalse();

        // 3. RegisterDeviceCommandHandler returns Forbidden on same-tenant cross-principal device hijack
        //    and scopes lookup by caller TenantId to prevent cross-tenant existence oracles.
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var devices = Substitute.For<IDeviceRegistrationRepository>();
        devices
            .GetByDeviceIdentifierAsync("dev-1", tenantA, Arg.Any<CancellationToken>())
            .Returns(
                new DeviceRegistration
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = Guid.NewGuid(),
                    TenantId = tenantA,
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantA);
        currentUser.ClaimTenantId.Returns(tenantA);
        currentUser.IsAdmin.Returns(false);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());

        var regDevice = new RegisterDeviceCommandHandler(
            devices,
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            idEnc
        );

        var hijack = await regDevice.Handle(
            new RegisterDeviceCommand("dev-1", "Phone", "ios", "push"),
            CancellationToken.None
        );
        hijack.IsSuccess.Should().BeFalse();
        hijack.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Tenant B registering the same DeviceIdentifier must not observe Tenant A's registration
        var tenantBUser = Substitute.For<ICurrentUser>();
        tenantBUser.Id.Returns(Guid.NewGuid());
        tenantBUser.TenantId.Returns(tenantB);
        tenantBUser.ClaimTenantId.Returns(tenantB);
        tenantBUser.IsAdmin.Returns(false);

        var regDeviceTenantB = new RegisterDeviceCommandHandler(
            devices,
            Substitute.For<IIdentityUnitOfWork>(),
            tenantBUser,
            idEnc
        );
        var tenantBResult = await regDeviceTenantB.Handle(
            new RegisterDeviceCommand("dev-1", "Phone B", "ios", "push-b"),
            CancellationToken.None
        );
        tenantBResult.IsSuccess.Should().BeTrue();
        await devices
            .Received(1)
            .AddAsync(
                Arg.Is<DeviceRegistration>(d =>
                    d.DeviceIdentifier == "dev-1" && d.TenantId == tenantB
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
