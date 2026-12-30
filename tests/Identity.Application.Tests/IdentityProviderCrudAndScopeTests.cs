using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Commands.Passkey;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.IdentityProvider;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Regression and acceptance tests for Wave 1 Identity Provider filters/CRUD,
/// SSRF-safe connection testing, BAM-02/03/04, SEC-02/06/07/10/12.
/// </summary>
public sealed class IdentityProviderCrudAndScopeTests
{
    private sealed class StubPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"HASH::{password}";

        public bool Verify(string password, string hash) => hash == Hash(password);
    }

    [Fact]
    public async Task IdentityProviderRepository_ShouldRespectInheritAndCustomModes_EvenWithNullAmbientTenant()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        await using (var seedDb = IdentityTestDbContextFactory.Create(null, dbName))
        {
            seedDb.IdentityProviders.AddRange(
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Global Google",
                    Slug = "google",
                    Protocol = "oidc",
                    TenantId = null,
                    EnabledForOperationalUsers = true,
                    IsActive = true,
                    DisplayOrder = 1,
                },
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Global Okta",
                    Slug = "okta",
                    Protocol = "oidc",
                    TenantId = null,
                    EnabledForOperationalUsers = true,
                    IsActive = true,
                    DisplayOrder = 2,
                },
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Tenant A Custom Google",
                    Slug = "google",
                    Protocol = "oidc",
                    TenantId = tenantA,
                    EnabledForOperationalUsers = true,
                    IsActive = true,
                    DisplayOrder = 0,
                },
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Tenant A Disabled",
                    Slug = "disabled-idp",
                    Protocol = "saml",
                    TenantId = tenantA,
                    EnabledForOperationalUsers = true,
                    IsActive = false,
                    DisplayOrder = 3,
                },
                new IdentityProvider
                {
                    Id = Guid.NewGuid(),
                    Name = "Tenant B Secret",
                    Slug = "b-idp",
                    Protocol = "oidc",
                    TenantId = tenantB,
                    EnabledForOperationalUsers = true,
                    IsActive = true,
                    DisplayOrder = 1,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        // Anonymous context: CurrentTenantId == null
        await using var anonDb = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repo = new IdentityProviderRepository(anonDb);

        var platformUsers = await repo.GetEnabledForOperationalUsersAsync(null, "inherit");
        platformUsers.Select(p => p.Slug).Should().BeEquivalentTo(["google", "okta"]);
        platformUsers.Should().OnlyContain(p => p.TenantId == null);

        // Inherit mode for tenant A: shadows global 'google', keeps global 'okta', excludes inactive & tenant B
        var inheritA = await repo.GetEnabledForOperationalUsersAsync(tenantA, "inherit");
        inheritA.Should().HaveCount(2);
        inheritA.First(p => p.Slug == "google").Name.Should().Be("Tenant A Custom Google");
        inheritA.Should().Contain(p => p.Slug == "okta" && p.TenantId == null);

        // Custom mode for tenant A: tenant A active only
        var customA = await repo.GetEnabledForOperationalUsersAsync(tenantA, "custom");
        customA.Should().ContainSingle().Which.Name.Should().Be("Tenant A Custom Google");
    }

    [Fact]
    public async Task OAuthApplicationRepository_MethodsShouldIgnoreAmbientTenantFilter()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantId = Guid.NewGuid();

        await using (var seedDb = IdentityTestDbContextFactory.Create(null, dbName))
        {
            seedDb.OAuthApplications.Add(
                new OAuthApplication
                {
                    Id = Guid.NewGuid(),
                    DisplayName = "Tenant SAML SP",
                    ClientId = "tenant-sp-client",
                    Protocol = "saml",
                    SamlSpEntityId = "https://sp.tenant.example/metadata",
                    TenantId = tenantId,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var anonDb = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repo = new OAuthApplicationRepository(anonDb);

        (await repo.GetBySamlSpEntityIdAsync("https://sp.tenant.example/metadata"))
            .Should()
            .NotBeNull();
        (await repo.ClientIdExistsAsync("tenant-sp-client")).Should().BeTrue();
        (await repo.CountByTenantIdAsync(tenantId)).Should().Be(1);
    }

    [Fact]
    public async Task IdentityProviderLifecycle_ShouldSupportTrustIdpMfa_IsActive_BlankSecret_AndCrossTenantIsolation()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var repo = Substitute.For<IIdentityProviderRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(ci.Arg<CancellationToken>())
            );
        var enc = Substitute.For<IIdEncryptionService>();
        var user = Substitute.For<ICurrentUser>();
        var loc = Substitute.For<ILocalizer>();
        var quota = Substitute.For<ITenantQuotaService>();
        var feat = Substitute.For<IFeatureChecker>();
        var tenantRepo = Substitute.For<ITenantRepository>();

        loc[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        enc.TryDecrypt("enc-idp").Returns(idpId);
        enc.Encrypt(Arg.Any<Guid>()).Returns("enc-idp");
        enc.EncryptString(Arg.Any<string>()).Returns(ci => "ENC::" + ci.Arg<string>());
        feat.IsEnabledAsync(
                tenantA,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        quota
            .CanCreateIdentityProviderAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        tenantRepo.IsActiveTenantAsync(tenantA, Arg.Any<CancellationToken>()).Returns(true);

        // Tenant A user creates IdP with blank ClientSecret, TrustIdpMfa=true, IsActive=false
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.TenantId.Returns(tenantA);
        user.ClaimTenantId.Returns(tenantA);

        IdentityProvider? captured = null;
        repo.AddAsync(Arg.Do<IdentityProvider>(p => captured = p), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<IdentityProvider>());

        var createHandler = new CreateIdentityProviderCommandHandler(
            repo,
            uow,
            enc,
            user,
            loc,
            quota,
            feat,
            tenantRepo
        );
        var created = await createHandler.Handle(
            new CreateIdentityProviderCommand(
                "Okta",
                "okta",
                "oidc",
                "https://okta.example.com",
                null,
                null,
                null,
                "cid",
                "   ",
                "openid",
                null,
                null,
                null,
                null,
                null,
                true,
                false,
                null,
                null,
                null,
                0,
                IsActive: false,
                TrustIdpMfa: true
            ),
            CancellationToken.None
        );

        created.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.ClientSecretEncrypted.Should().BeNull();
        captured.IsActive.Should().BeFalse();
        captured.TrustIdpMfa.Should().BeTrue();

        // Cross-tenant access (Tenant B tries to get/update/delete Tenant A's IdP) -> NotFound
        user.TenantId.Returns(tenantB);
        user.ClaimTenantId.Returns(tenantB);
        repo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(captured);

        var getByIdHandler = new GetIdentityProviderByIdQueryHandler(repo, enc, loc, user);
        var crossGet = await getByIdHandler.Handle(
            new GetIdentityProviderByIdQuery("enc-idp"),
            CancellationToken.None
        );
        crossGet.IsFailure.Should().BeTrue();
        crossGet.Error.Code.Should().Be("NotFound");

        var updateHandler = new UpdateIdentityProviderCommandHandler(repo, uow, enc, loc, user);
        var crossUpd = await updateHandler.Handle(
            new UpdateIdentityProviderCommand(
                "enc-idp",
                "Hack",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                IsActive: true,
                TrustIdpMfa: false
            ),
            CancellationToken.None
        );
        crossUpd.IsFailure.Should().BeTrue();
        crossUpd.Error.Code.Should().Be("NotFound");

        // Tenant user trying to supply TargetTenantId -> Forbidden
        var tenantEscalation = await updateHandler.Handle(
            new UpdateIdentityProviderCommand(
                "enc-idp",
                "Hack",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            )
            {
                TargetTenantId = tenantA,
            },
            CancellationToken.None
        );
        tenantEscalation.IsFailure.Should().BeTrue();
        tenantEscalation.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task TestConnection_ShouldBlockSsrf_AndVerifySamlCert()
    {
        var idpId = Guid.NewGuid();
        var repo = Substitute.For<IIdentityProviderRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var loc = Substitute.For<ILocalizer>();
        var probe = Substitute.For<IIdpConnectionProbe>();
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedUser.Returns(true);

        enc.TryDecrypt("enc-idp").Returns(idpId);
        loc[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        // 1. OIDC SSRF block
        repo.GetByIdAsync(idpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = idpId,
                    Name = "Internal",
                    Slug = "internal",
                    Protocol = "oidc",
                    Authority = "https://169.254.169.254/latest",
                    ClientId = "cid",
                }
            );
        probe
            .GetAsync(
                "https://169.254.169.254/latest/.well-known/openid-configuration",
                Arg.Any<CancellationToken>()
            )
            .Returns(IdpConnectionProbeResult.Failed("blocked"));

        var handler = new TestIdentityProviderConnectionCommandHandler(repo, enc, loc, probe, user);
        var ssrfRes = await handler.Handle(
            new TestIdentityProviderConnectionCommand("enc-idp"),
            CancellationToken.None
        );
        ssrfRes.IsSuccess.Should().BeTrue();
        ssrfRes.Value.IsSuccess.Should().BeFalse();

        // 2. SAML valid X.509 cert + reachable SSO URL
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(
            "CN=idp.example.com",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        using var cert = req.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(60)
        );
        var pem = cert.ExportCertificatePem();

        repo.GetByIdAsync(idpId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = idpId,
                    Name = "Okta SAML",
                    Slug = "okta-saml",
                    Protocol = "saml",
                    SamlIdpEntityId = "https://idp.example.com",
                    SamlSsoUrl = "https://idp.example.com/sso/saml",
                    SamlCertificate = pem,
                }
            );
        probe
            .GetAsync("https://idp.example.com/sso/saml", Arg.Any<CancellationToken>())
            .Returns(new IdpConnectionProbeResult(true, 200, null, null));

        var samlRes = await handler.Handle(
            new TestIdentityProviderConnectionCommand("enc-idp"),
            CancellationToken.None
        );
        samlRes.Value.IsSuccess.Should().BeTrue();
        samlRes.Value.DiscoveredIssuer.Should().Be("https://idp.example.com");
    }

    [Fact]
    public void IdentityProviderValidators_ShouldEnforceExpandedColumnLimits()
    {
        var validator = new CreateIdentityProviderCommandValidator();
        var validCert = new string('A', 15000);
        var validMapping = "{\"sub\":\"oid\"}";

        var ok = validator.Validate(
            new CreateIdentityProviderCommand(
                "Okta",
                "okta",
                "saml",
                null,
                null,
                null,
                null,
                null,
                null,
                new string('a', 900),
                "https://app.example.com/cb",
                "https://idp.example.com",
                "https://idp.example.com/sso",
                validCert,
                validMapping,
                true,
                false,
                null,
                null,
                null,
                0
            )
        );
        ok.IsValid.Should().BeTrue();

        var tooLongCert = validator.Validate(
            new CreateIdentityProviderCommand(
                "Okta",
                "okta",
                "saml",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "https://idp.example.com",
                "https://idp.example.com/sso",
                new string('A', 16001),
                null,
                true,
                false,
                null,
                null,
                null,
                0
            )
        );
        tooLongCert.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Bam04_UnknownOrInactiveTenant_ShouldFailClosedOnResolveAndProviderQueries()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var custRepo = Substitute.For<ICustomizationRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var loc = Substitute.For<ILocalizer>();
        loc.NotFound(Arg.Any<string>()).Returns("Tenant not found");

        tenantRepo.GetByCodeAsync("NOPE", Arg.Any<CancellationToken>()).Returns((Tenant?)null);
        var resolveHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            domainRepo,
            custRepo,
            Substitute.For<ISecurityPolicyService>(),
            enc,
            loc
        );

        var unknown = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery(null, "NOPE"),
            CancellationToken.None
        );
        unknown.IsFailure.Should().BeTrue();
        unknown.Error.Code.Should().Be(ErrorCodes.NotFound);

        var inactiveTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "INACT",
            Name = "Inactive",
            IsActive = false,
        };
        tenantRepo.GetByCodeAsync("INACT", Arg.Any<CancellationToken>()).Returns(inactiveTenant);
        tenantRepo
            .GetByIdWithSettingsAsync(inactiveTenant.Id, Arg.Any<CancellationToken>())
            .Returns(inactiveTenant);

        var inactive = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery(null, "INACT"),
            CancellationToken.None
        );
        inactive.IsFailure.Should().BeTrue();

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        var dl = Substitute.For<IDownloadService>();
        var idpQueryHandler = new GetEnabledIdentityProvidersQueryHandler(
            idpRepo,
            enc,
            dl,
            NullLogger<GetEnabledIdentityProvidersQueryHandler>.Instance,
            tenantRepo
        );
        var idpRes = await idpQueryHandler.Handle(
            new GetEnabledIdentityProvidersQuery(inactiveTenant.Id, IsOperationalUserFlow: true),
            CancellationToken.None
        );
        idpRes.IsFailure.Should().BeTrue();
        await idpRepo
            .DidNotReceiveWithAnyArgs()
            .GetEnabledForOperationalUsersAsync(default, default!, default);
    }

    [Fact]
    public async Task AccountSecurity_AndFederatedLink_ShouldListLiveDbProviders_AndPreventLockoutOnUnlink()
    {
        var userId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    Username = "plat",
                    Email = "p@scripe.org",
                    PasswordHash = "",
                    TenantId = null,
                }
            );
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        passkeyRepo.CountByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(0);

        var sovRepo = Substitute.For<ISovereignAccountRepository>();
        var secEval = Substitute.For<ISovereignAccountSecurityEvaluator>();
        secEval
            .EvaluateIpAllowlistAsync(userId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns((true, null));
        var sudo = Substitute.For<ISudoService>();
        sudo.GetStatusAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new SudoStatusDto(false, null, null, ["totp"], "AnyFactor", null));
        var enc = Substitute.For<IIdEncryptionService>();
        var idpId = Guid.NewGuid();
        enc.Encrypt(idpId).Returns("enc-okta");
        enc.TryDecrypt("enc-okta").Returns(idpId);
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        var okta = new IdentityProvider
        {
            Id = idpId,
            Name = "Platform Okta",
            Slug = "okta",
            Protocol = "oidc",
            Authority = "https://okta.example.com",
            EnabledForOperationalUsers = true,
            IsActive = true,
            DisplayOrder = 1,
        };
        idpRepo
            .GetEnabledForOperationalUsersAsync(null, "inherit", Arg.Any<CancellationToken>())
            .Returns([okta]);

        var extRepo = Substitute.For<IExternalLoginRepository>();
        extRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);

        var secHandler = new GetAccountSecurityQueryHandler(
            currentUser,
            userRepo,
            passkeyRepo,
            sovRepo,
            secEval,
            sudo,
            enc,
            loc,
            featureChecker: null,
            idpRepository: idpRepo,
            tenantRepository: Substitute.For<ITenantRepository>(),
            externalLoginRepository: extRepo,
            downloadService: Substitute.For<IDownloadService>(),
            logger: NullLogger<GetAccountSecurityQueryHandler>.Instance
        );

        var secRes = await secHandler.Handle(new GetAccountSecurityQuery(), CancellationToken.None);
        secRes.IsSuccess.Should().BeTrue();
        secRes.Value.IsSsoFeatureEnabled.Should().BeTrue();
        secRes.Value.AvailableSsoProviders.Should().ContainSingle();
        secRes.Value.AvailableSsoProviders![0].EncryptedId.Should().Be("enc-okta");
        secRes.Value.AvailableSsoProviders![0].Scope.Should().Be("Global");

        // Initiate link
        var oidc = Substitute.For<IOidcClientService>();
        oidc.CreateChallengeAsync(
                idpId,
                "https://app.example.com/sso/callback",
                ExternalAuthPurposes.Link,
                userId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OidcChallengeResult
                {
                    AuthorizationUrl = "https://okta.example.com/auth?state=xyz",
                    CodeVerifier = "cv",
                    State = "xyz",
                }
            );
        var saml = Substitute.For<ISamlClientService>();

        var initHandler = new InitiateUserExternalLoginLinkCommandHandler(
            currentUser,
            idpRepo,
            Substitute.For<ITenantRepository>(),
            enc,
            oidc,
            saml,
            loc
        );
        var initRes = await initHandler.Handle(
            new InitiateUserExternalLoginLinkCommand(
                "enc-okta",
                "https://app.example.com/sso/callback",
                "https://api.example.com/cb"
            ),
            CancellationToken.None
        );
        initRes.IsSuccess.Should().BeTrue();
        initRes.Value.AuthorizationUrl.Should().Contain("state=xyz");
        initRes.Value.Protocol.Should().Be("oidc");

        // Unlink sole auth method blocked (no password, 0 passkeys, 1 link)
        var loginId = Guid.NewGuid();
        extRepo
            .GetByIdAsync(loginId, Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    Id = loginId,
                    UserId = userId,
                    ProviderName = "okta",
                    ProviderKey = "sub-1",
                }
            );
        extRepo.CountByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(1);

        var unlinkHandler = new UnlinkUserExternalAccountCommandHandler(
            extRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            userRepo,
            passkeyRepo
        );
        var unlinkRes = await unlinkHandler.Handle(
            new UnlinkUserExternalAccountCommand(userId, loginId),
            CancellationToken.None
        );
        unlinkRes.IsFailure.Should().BeTrue();
        unlinkRes.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Sec07_TenantSettings_ShouldEnforceBounds_SafeUrls_AndBlockTenantSelfEditOfQuotasAndAudit()
    {
        var settingsValidator = new UpdateTenantSettingsCommandValidator();
        var policyValidator = new UpdateTenantSecurityPolicyCommandValidator();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    IdentityProviderMode: "invalid",
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    PasswordMinLength: 4,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    LoginLockoutThreshold: 1,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(new UpdateTenantSettingsCommand("tid", AuditRetentionDays: 5))
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(new UpdateTenantSettingsCommand("tid", LogoUrl: "javascript:alert(1)"))
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(
                new UpdateTenantSettingsCommand("tid", LogoUrl: "https://cdn.example.com/logo.png")
            )
            .IsValid.Should()
            .BeTrue();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    IdentityProviderMode: "custom",
                    PasswordMinLength: 12,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeTrue();

        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Org",
                    Code = "ORG",
                    IsActive = true,
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        MaxUsers = 5,
                        AuditEnabled = true,
                        AuditRetentionDays = 90,
                    },
                }
            );
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        var loc = Substitute.For<ILocalizer>();

        var currentHandler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            user,
            Substitute.For<IIdentityUnitOfWork>(),
            loc
        );

        var selfRaise = await currentHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(MaxUsers: 999),
            CancellationToken.None
        );
        selfRaise.IsFailure.Should().BeTrue();
        selfRaise.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Sec06_BeginPasskeyRegistration_ShouldRejectMissingOrInvalidSudoToken()
    {
        var userId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        var sudo = Substitute.For<ISudoService>();
        sudo.ValidateCurrentSessionElevationAsync(
                userId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Sudo required",
                    null,
                    null
                )
            );

        var handler = new BeginPasskeyRegistrationHandler(
            user,
            Substitute.For<IUserRepository>(),
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            NullLogger<BeginPasskeyRegistrationHandler>.Instance,
            sudoService: sudo
        );

        var result = await handler.Handle(
            new BeginPasskeyRegistrationCommand("My Key", "platform"),
            CancellationToken.None
        );
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.SudoRequired");
    }

    [Fact]
    public async Task Sec10_RoleAndUserSeeder_ShouldFailClosedInStaging_AndSetMustChangePasswordInDevFallback()
    {
        var hasher = new StubPasswordHasher();
        var priorEnv = Environment.GetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", null);

            await using var stagingDb = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var stagingHost = Substitute.For<IHostEnvironment>();
            stagingHost.EnvironmentName.Returns("Staging");

            var act = () =>
                RoleAndUserSeeder.SyncAsync(
                    stagingDb,
                    hasher,
                    [],
                    NullLogger.Instance,
                    CancellationToken.None,
                    hostEnvironment: stagingHost
                );
            await Assert.ThrowsAsync<InvalidOperationException>(act);

            await using var devDb = IdentityTestDbContextFactory.Create(
                null,
                Guid.NewGuid().ToString("N")
            );
            var devHost = Substitute.For<IHostEnvironment>();
            devHost.EnvironmentName.Returns(Environments.Development);

            await RoleAndUserSeeder.SyncAsync(
                devDb,
                hasher,
                [],
                NullLogger.Instance,
                CancellationToken.None,
                hostEnvironment: devHost
            );
            var seeded = await devDb
                .Users.AsNoTracking()
                .FirstAsync(a => a.Username == "superadmin");
            seeded.MustChangePassword.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERUSER_INITIAL_PASSWORD", priorEnv);
        }
    }
}
