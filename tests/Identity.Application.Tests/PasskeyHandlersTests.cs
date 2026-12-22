using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.User;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Queries.Passkey;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class PasskeyHandlersTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IAdminPasskeyRepository _passkeyRepository =
        Substitute.For<IAdminPasskeyRepository>();
    private readonly IWebAuthnChallengeRepository _challengeRepository =
        Substitute.For<IWebAuthnChallengeRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IWebAuthnService _webAuthnService = Substitute.For<IWebAuthnService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IIdEncryptionService _idEncryptionService =
        Substitute.For<IIdEncryptionService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IOptions<SecurityOptions> _securityOptions =
        Microsoft.Extensions.Options.Options.Create(new SecurityOptions());

    public PasskeyHandlersTests()
    {
        _localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(call => (string)call[0]);
    }

    [Fact]
    public async Task BeginRegistration_ShouldReturnOptions_WhenAdminExists()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "testadmin",
            FirstName = "Test",
            LastName = "Admin",
        };
        _currentUser.Id.Returns(adminId);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _passkeyRepository
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());

        var dummyChallenge = new byte[] { 1, 2, 3, 4 };
        var dummyRegOptions = new RegistrationOptionsDto(
            RpId: "localhost",
            RpName: "SCRIPE",
            PubKeyCredParams: new List<PublicKeyCredentialParam>(),
            Timeout: 60000,
            Attestation: "none",
            AuthenticatorSelection: new AuthenticatorSelection("required", "preferred", "platform")
        );
        _webAuthnService
            .BeginRegistrationWithModeAsync(
                adminId,
                admin.Username,
                "Test Admin",
                Arg.Any<IReadOnlyList<byte[]>>(),
                mode: Arg.Any<string?>(),
                origin: Arg.Any<string?>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyRegistrationBeginResult(
                    dummyRegOptions,
                    dummyChallenge,
                    "{\"rp\":{\"id\":\"localhost\"}}",
                    "platform",
                    "http://localhost:3000"
                )
            );

        var handler = new BeginPasskeyRegistrationHandler(
            _currentUser,
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyRegistrationHandler>>()
        );

        var result = await handler.Handle(
            new BeginPasskeyRegistrationCommand("My Phone", Mode: "platform"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RpId.Should().Be("localhost");
        result.Value.Mode.Should().Be("platform");
        result.Value.ChallengeToken.Should().NotBeNullOrWhiteSpace();
        result.Value.Challenge.Should().Be(WebAuthnChallengeHelper.ToBase64Url(dummyChallenge));
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c =>
                    c.AdminId == adminId
                    && c.Challenge == WebAuthnChallengeHelper.ToBase64Url(dummyChallenge)
                    && c.OptionsJson == "{\"rp\":{\"id\":\"localhost\"}}"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_ShouldStorePasskey_WhenChallengeIsValid()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var challengeBytes = new byte[] { 5, 6, 7, 8 };
        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);
        var optionsJson =
            "{\"challenge\":\"BQYHCA\",\"authenticatorSelection\":{\"authenticatorAttachment\":\"platform\"}}";
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            AdminId = adminId,
            CeremonyType = "registration",
            OptionsJson = optionsJson,
            Origin = "http://localhost:3000",
        };

        var clientDataJson =
            $"{{\"type\":\"webauthn.create\",\"challenge\":\"{challengeB64Url}\",\"origin\":\"http://localhost:3000\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "registration",
                adminId,
                "http://localhost:3000",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var credentialId = new byte[] { 10, 20, 30 };
        var publicKey = new byte[] { 40, 50, 60 };
        var winHelloAaguid = Guid.Parse("08987058-cadc-4b81-b6e1-30de50dcbe96");
        _webAuthnService
            .CompleteRegistrationWithOptionsAsync(
                optionsJson,
                Arg.Any<byte[]?>(),
                "attestation-base64",
                clientDataJsonBase64,
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<Func<byte[], CancellationToken, Task<bool>>>(),
                "http://localhost:3000",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAttestationVerificationResult(
                    CredentialId: credentialId,
                    PublicKey: publicKey,
                    SignCount: 1u,
                    IsDiscoverable: true,
                    AaGuid: winHelloAaguid,
                    AttestationType: "none",
                    DeviceType: "MultiDevice",
                    IsBackedUp: true,
                    Transports: new[] { "internal", "hybrid" }
                )
            );

        _passkeyRepository
            .CredentialExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryptionService.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var handler = new CompletePasskeyRegistrationHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _auditService,
            _idEncryptionService,
            Substitute.For<ILogger<CompletePasskeyRegistrationHandler>>()
        );

        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "attestation-base64",
                clientDataJsonBase64,
                "My Laptop",
                new[] { "internal" }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DeviceName.Should().Be("My Laptop");
        result.Value.PasskeyId.Should().Be("encrypted-id");
        result.Value.CredentialIdMasked.Should().NotBeNullOrWhiteSpace();
        await _passkeyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<UserPasskey>(p =>
                    p.AdminId == adminId
                    && p.DeviceName == "My Laptop"
                    && p.Aaguid == winHelloAaguid.ToString()
                    && p.Transports == "internal,hybrid"
                    && p.AttachmentMode == "platform"
                    && p.DeviceType == "MultiDevice"
                    && p.IsBackedUp
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_ShouldEvictCaches_AndRejectReplay_WhenAtomicConsumeReturnsNullOnSecondCall()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var challengeBytes = new byte[] { 1, 2, 3, 4, 5 };
        var (b64Url, _, _) = WebAuthnChallengeHelper.NormalizeChallengeVariations(
            Convert.ToBase64String(challengeBytes)
        );
        var clientDataJson = $"{{\"type\":\"webauthn.create\",\"challenge\":\"{b64Url}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        var cache = new MemoryCache(new MemoryCacheOptions());
        cache.Set(
            $"passkey_challenge:{b64Url}",
            new CachedWebAuthnChallenge(
                adminId,
                challengeBytes,
                "registration",
                DateTime.UtcNow.AddMinutes(5),
                Guid.NewGuid()
            ),
            TimeSpan.FromMinutes(5)
        );

        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = b64Url,
            AdminId = adminId,
            CeremonyType = "registration",
            OptionsJson = "{\"rp\":{\"id\":\"localhost\"}}",
        };

        // First call returns consumed challenge; replay returns null
        _challengeRepository
            .ConsumeAtomicallyAsync(
                Arg.Any<string>(),
                "registration",
                adminId,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge, (WebAuthnChallenge?)null);

        _webAuthnService
            .CompleteRegistrationWithOptionsAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<Func<byte[], CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAttestationVerificationResult(
                    new byte[] { 10, 20, 30 },
                    new byte[] { 40, 50, 60 },
                    1u,
                    true,
                    Guid.Empty,
                    "none",
                    "SingleDevice",
                    false,
                    new[] { "internal" }
                )
            );
        _passkeyRepository
            .CredentialExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryptionService.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var handler = new CompletePasskeyRegistrationHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _auditService,
            _idEncryptionService,
            Substitute.For<ILogger<CompletePasskeyRegistrationHandler>>(),
            cache
        );

        var cmd = new CompletePasskeyRegistrationCommand(
            "attestation-base64",
            clientDataJsonBase64,
            "Cache Laptop",
            new[] { "internal" }
        );

        var first = await handler.Handle(cmd, CancellationToken.None);
        var replay = await handler.Handle(cmd, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        replay.IsFailure.Should().BeTrue();
        cache.TryGetValue($"passkey_challenge:{b64Url}", out _).Should().BeFalse();
        await _passkeyRepository
            .Received(1)
            .AddAsync(Arg.Any<UserPasskey>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BeginAuthentication_ShouldReturnOptions()
    {
        var dummyChallenge = new byte[] { 11, 12, 13 };
        var dummyAuthOptions = new AuthenticationOptionsDto(
            RpId: "localhost",
            Timeout: 60000,
            UserVerification: "preferred"
        );
        _webAuthnService
            .BeginAuthenticationWithOptionsAsync(
                Arg.Any<IReadOnlyList<(byte[], string?)>?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAuthenticationBeginResult(
                    dummyAuthOptions,
                    dummyChallenge,
                    "{\"rpId\":\"localhost\"}",
                    "http://localhost:3000"
                )
            );

        _idEncryptionService.TryDecrypt("tenant-1").Returns(Guid.Empty);

        var handler = new BeginPasskeyAuthenticationHandler(
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyAuthenticationHandler>>(),
            idEncryption: _idEncryptionService
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand("testadmin", "tenant-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RpId.Should().Be("localhost");
        result.Value.Challenge.Should().Be(WebAuthnChallengeHelper.ToBase64Url(dummyChallenge));
        result.Value.ChallengeToken.Should().NotBeNullOrWhiteSpace();
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c =>
                    c.CeremonyType == "authentication"
                    && c.Challenge == WebAuthnChallengeHelper.ToBase64Url(dummyChallenge)
                    && c.OptionsJson == "{\"rpId\":\"localhost\"}"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BeginAuthentication_ShouldRejectMalformedTenantId_FailClosed()
    {
        _idEncryptionService.TryDecrypt("bad-tenant-id").Returns((Guid?)null);

        var handler = new BeginPasskeyAuthenticationHandler(
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyAuthenticationHandler>>(),
            idEncryption: _idEncryptionService
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand("testadmin", "bad-tenant-id"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldIssueTokens_WhenAssertionIsValid()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "testadmin",
            IsActive = true,
            IsAccountActivated = true,
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = Convert.ToBase64String(new byte[] { 1, 2, 3 }),
            PublicKey = Convert.ToBase64String(new byte[] { 4, 5, 6 }),
            SignatureCounter = 0,
            DeviceName = "YubiKey",
        };

        _passkeyRepository
            .GetByCredentialIdAsync(passkey.CredentialId, Arg.Any<CancellationToken>())
            .Returns(passkey);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeBytes = new byte[] { 14, 15, 16 };
        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);
        var optionsJson = "{\"rpId\":\"localhost\"}";
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            CeremonyType = "authentication",
            OptionsJson = optionsJson,
            Origin = "http://localhost:3000",
        };

        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\",\"origin\":\"http://localhost:3000\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                "http://localhost:3000",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var credIdBytes = Convert.FromBase64String(passkey.CredentialId);
        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                optionsJson,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                "http://localhost:3000",
                Arg.Any<CancellationToken>()
            )
            .Returns(new PasskeyAssertionVerificationResult(credIdBytes, 1u, null, true));

        var tokenData = new TokenGenerationModel(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: null,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService.ExtractTokenData(admin).Returns(tokenData);

        _jwtService
            .GenerateAdminToken(adminId, "testadmin", null, "", false)
            .Returns("access-token-123");
        _jwtService.GenerateRefreshToken().Returns("refresh-token-123");

        var userResponse = new UserResponse(
            Id: "admin-id",
            Username: "testadmin",
            FirstName: "Test",
            LastName: "Admin",
            PhoneNumber: null,
            Email: "admin@example.test",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null,
            Notes: null,
            Roles: new List<UserRoleResponse>(),
            Permissions: new List<string>(),
            TenantId: null,
            TenantName: null,
            IsSuperAdmin: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
        _mapper.Map<UserResponse>(admin).Returns(userResponse);

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                passkey.CredentialId,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "My Phone",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("access-token-123");
        result.Value.RefreshToken.Should().Be("refresh-token-123");
        passkey.SignatureCounter.Should().Be(1);
        passkey.IsBackedUp.Should().BeTrue();
        await _challengeRepository
            .Received(1)
            .ConsumeAtomicallyAsync(
                Arg.Any<string>(),
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.UserId == adminId && rt.Token == "refresh-token-123"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldPropagateMustChangePassword_WhenAdminRequiresFirstLoginChange()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "firstlogin",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 1, 2, 3, 4 }),
            PublicKey = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 4, 5, 6, 7 }),
            SignatureCounter = 0,
            DeviceName = "Windows Hello",
        };

        _passkeyRepository
            .GetByCredentialIdAsync(passkey.CredentialId, Arg.Any<CancellationToken>())
            .Returns(passkey);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 9, 8, 7 });
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            CeremonyType = "authentication",
            OptionsJson = "{\"rpId\":\"localhost\"}",
        };
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var credIdBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.CredentialId);
        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                challenge.OptionsJson,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                Arg.Any<string>(),
                clientDataJsonBase64,
                Arg.Any<string>(),
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAssertionVerificationResult(
                    credIdBytes,
                    1u,
                    null,
                    false,
                    UserVerified: false
                )
            );

        var tokenData = new TokenGenerationModel(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: null,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService.ExtractTokenData(admin).Returns(tokenData);
        _jwtService
            .GenerateAdminToken(adminId, "firstlogin", null, "", true)
            .Returns("mcp-jwt-token");
        _jwtService.GenerateRefreshToken().Returns("refresh-mcp");
        _mapper.Map<UserResponse>(admin).Returns((UserResponse)null!);

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                passkey.CredentialId,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "Laptop",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MustChangePassword.Should().BeTrue();
        result.Value.AccessToken.Should().Be("mcp-jwt-token");
        _jwtService.Received(1).GenerateAdminToken(adminId, "firstlogin", null, "", true);
    }

    /// <summary>
    /// Ensures a non-UV WebAuthn assertion still triggers a 2FA challenge for TOTP-enrolled admins,
    /// whereas a WebAuthn AAL2+ assertion with UP+UV satisfies MFA directly (HIGH-11).
    /// </summary>
    [Fact]
    public async Task VerifyAuthentication_ShouldReturnRequires2FA_WhenAdminHasTwoFactor_AndNotUserVerified()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "mfa-admin",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = Convert.ToBase64String(new byte[] { 21, 22, 23 }),
            PublicKey = Convert.ToBase64String(new byte[] { 24, 25, 26 }),
            SignatureCounter = 0,
            DeviceName = "YubiKey MFA",
        };

        _passkeyRepository
            .GetByCredentialIdAsync(passkey.CredentialId, Arg.Any<CancellationToken>())
            .Returns(passkey);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        var challengeBytes = new byte[] { 27, 28, 29 };
        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            CeremonyType = "authentication",
            OptionsJson = "{\"rpId\":\"localhost\"}",
        };

        var clientDataJson = $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var credIdBytes = Convert.FromBase64String(passkey.CredentialId);
        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                challenge.OptionsJson,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAssertionVerificationResult(
                    credIdBytes,
                    1u,
                    null,
                    false,
                    UserVerified: false
                )
            );

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                passkey.CredentialId,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "My Phone",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.AccessToken.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();

        // Clone/replay protection must still be persisted even though no session is issued.
        passkey.SignatureCounter.Should().Be(1);
        await _challengeRepository
            .Received(1)
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());

        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldSatisfyMfaAndIssueTokens_WhenAdminHasTwoFactor_AndUserVerified()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "mfa-uv-admin",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = Convert.ToBase64String(new byte[] { 31, 32, 33 }),
            PublicKey = Convert.ToBase64String(new byte[] { 34, 35, 36 }),
            SignatureCounter = 0,
            DeviceName = "Biometric Passkey",
        };
        _passkeyRepository
            .GetByCredentialIdAsync(passkey.CredentialId, Arg.Any<CancellationToken>())
            .Returns(passkey);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 37, 38, 39 });
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            CeremonyType = "authentication",
            OptionsJson = "{\"rpId\":\"localhost\"}",
        };
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );
        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        var credIdBytes = Convert.FromBase64String(passkey.CredentialId);
        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                challenge.OptionsJson,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAssertionVerificationResult(
                    credIdBytes,
                    1u,
                    null,
                    false,
                    UserVerified: true
                )
            );

        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    [],
                    [],
                    null,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _jwtService
            .GenerateAdminToken(
                adminId,
                "mfa-uv-admin",
                null,
                "",
                false,
                null,
                false,
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<int?>()
            )
            .Returns("aal2-uv-jwt");
        _jwtService.GenerateRefreshToken().Returns("aal2-uv-refresh");
        _jwtService.ExpiryMinutes.Returns(60);

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                passkey.CredentialId,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "Laptop",
                "127.0.0.1",
                StaySignedIn: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeFalse();
        result.Value.AccessToken.Should().Be("aal2-uv-jwt");
        result.Value.RefreshToken.Should().Be("aal2-uv-refresh");
        result.Value.StaySignedIn.Should().BeTrue();
    }

    [Fact]
    public async Task ListPasskeys_ShouldReturnPasskeys()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var passkeys = new List<UserPasskey>
        {
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                DeviceName = "YubiKey",
                CredentialId = "cred-1",
                CreatedAt = DateTime.UtcNow,
            },
        };
        _passkeyRepository
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(passkeys);
        _idEncryptionService.Encrypt(Arg.Any<Guid>()).Returns("encrypted-passkey-id");

        var handler = new ListPasskeysQueryHandler(
            _currentUser,
            _passkeyRepository,
            _idEncryptionService
        );

        var result = await handler.Handle(new ListPasskeysQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value[0].DeviceName.Should().Be("YubiKey");
        result.Value[0].Id.Should().Be("encrypted-passkey-id");
    }

    [Fact]
    public async Task RenamePasskey_ShouldUpdateDeviceName_WhenOwnerRequests()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        const string encryptedPasskeyId = "enc-passkey-1";
        _currentUser.Id.Returns(adminId);
        _idEncryptionService.TryDecrypt(encryptedPasskeyId).Returns(passkeyId);

        var passkey = new UserPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            DeviceName = "Old Name",
        };
        _passkeyRepository.GetByIdAsync(passkeyId, Arg.Any<CancellationToken>()).Returns(passkey);

        var handler = new RenamePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            _idEncryptionService,
            _unitOfWork,
            _localizer,
            Substitute.For<ILogger<RenamePasskeyHandler>>()
        );

        var result = await handler.Handle(
            new RenamePasskeyCommand(encryptedPasskeyId, "New Name"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        passkey.DeviceName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RenamePasskey_ShouldReturn403Forbidden_And404NotFound_OnInvalidOwnershipOrId()
    {
        var adminId = Guid.NewGuid();
        var otherPasskeyId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _idEncryptionService.TryDecrypt("bad-id").Returns((Guid?)null);
        _idEncryptionService.TryDecrypt("other-id").Returns(otherPasskeyId);
        _passkeyRepository
            .GetByIdAsync(otherPasskeyId, Arg.Any<CancellationToken>())
            .Returns(
                new UserPasskey
                {
                    Id = otherPasskeyId,
                    AdminId = Guid.NewGuid(),
                    DeviceName = "Other",
                }
            );

        var handler = new RenamePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            _idEncryptionService,
            _unitOfWork,
            _localizer,
            Substitute.For<ILogger<RenamePasskeyHandler>>()
        );

        var badIdResult = await handler.Handle(
            new RenamePasskeyCommand("bad-id", "New Name"),
            CancellationToken.None
        );
        var foreignResult = await handler.Handle(
            new RenamePasskeyCommand("other-id", "New Name"),
            CancellationToken.None
        );

        badIdResult.IsFailure.Should().BeTrue();
        badIdResult.Error.Type.Should().Be(ErrorType.NotFound);
        foreignResult.IsFailure.Should().BeTrue();
        foreignResult.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task RemovePasskey_ShouldDeletePasskey_WhenOwnerAndSudoPolicyPermit()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        const string encryptedPasskeyId = "enc-passkey-remove";
        _currentUser.Id.Returns(adminId);
        _idEncryptionService.TryDecrypt(encryptedPasskeyId).Returns(passkeyId);

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .CanRemovePasskeyAsync(adminId, passkeyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var passkey = new UserPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            DeviceName = "Touch ID",
        };
        _passkeyRepository.GetByIdAsync(passkeyId, Arg.Any<CancellationToken>()).Returns(passkey);

        var handler = new RemovePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            sudoService,
            _idEncryptionService,
            _unitOfWork,
            _auditService,
            _localizer,
            Substitute.For<ILogger<RemovePasskeyHandler>>()
        );

        var result = await handler.Handle(
            new RemovePasskeyCommand(encryptedPasskeyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _passkeyRepository.Received(1).Delete(passkey);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemovePasskey_ShouldReturn422LastCredentialLocked_And403And404Guards()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        var otherPasskeyId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _idEncryptionService.TryDecrypt("bad-id").Returns((Guid?)null);
        _idEncryptionService.TryDecrypt("other-id").Returns(otherPasskeyId);
        _idEncryptionService.TryDecrypt("last-id").Returns(passkeyId);

        _passkeyRepository
            .GetByIdAsync(otherPasskeyId, Arg.Any<CancellationToken>())
            .Returns(
                new UserPasskey
                {
                    Id = otherPasskeyId,
                    AdminId = Guid.NewGuid(),
                    DeviceName = "Foreign",
                }
            );
        _passkeyRepository
            .GetByIdAsync(passkeyId, Arg.Any<CancellationToken>())
            .Returns(
                new UserPasskey
                {
                    Id = passkeyId,
                    AdminId = adminId,
                    DeviceName = "Final Key",
                }
            );

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .CanRemovePasskeyAsync(adminId, passkeyId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure(
                    Error.Validation(
                        "Identity.LastCredentialLocked",
                        "Cannot remove your final phishing-resistant passkey while strict policy is active."
                    )
                )
            );

        var handler = new RemovePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            sudoService,
            _idEncryptionService,
            _unitOfWork,
            _auditService,
            _localizer,
            Substitute.For<ILogger<RemovePasskeyHandler>>()
        );

        var malformed = await handler.Handle(
            new RemovePasskeyCommand("bad-id"),
            CancellationToken.None
        );
        var forbidden = await handler.Handle(
            new RemovePasskeyCommand("other-id"),
            CancellationToken.None
        );
        var locked = await handler.Handle(
            new RemovePasskeyCommand("last-id"),
            CancellationToken.None
        );

        malformed.Error.Type.Should().Be(ErrorType.NotFound);
        forbidden.Error.Type.Should().Be(ErrorType.Forbidden);
        locked.Error.Type.Should().Be(ErrorType.Validation);
        locked.Error.Code.Should().Be("Identity.LastCredentialLocked");
        _passkeyRepository.DidNotReceive().Delete(Arg.Any<UserPasskey>());
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldIssueSessionBoundSudoToken_WhenAssertionIsValid()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.IsAdmin.Returns(true);

        var credentialIdBytes = new byte[] { 1, 2, 3 };
        var publicKeyBytes = new byte[] { 4, 5, 6 };
        var credentialIdB64Url = WebAuthnChallengeHelper.ToBase64Url(credentialIdBytes);
        var passkey = new UserPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            CredentialId = credentialIdB64Url,
            PublicKey = WebAuthnChallengeHelper.ToBase64Url(publicKeyBytes),
            DeviceName = "MacBook Pro Touch ID",
            SignatureCounter = 5,
        };
        _passkeyRepository
            .GetByCredentialIdAsync(credentialIdB64Url, Arg.Any<CancellationToken>())
            .Returns(passkey);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 10, 20, 30, 40 });
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeB64Url,
            AdminId = adminId,
            CeremonyType = "sudo",
            OptionsJson = "{\"rpId\":\"localhost\"}",
        };
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "sudo",
                adminId,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(challenge);

        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                challenge.OptionsJson,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                5,
                "auth-data",
                clientDataJsonBase64,
                "sig",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PasskeyAssertionVerificationResult(credentialIdBytes, 6u, null, true));

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .EnsureNotLockedOutAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var expiresAt = DateTime.UtcNow.AddMinutes(15);
        sudoService
            .IssueElevationTicketAsync(adminId, "passkey", Arg.Any<CancellationToken>())
            .Returns(
                new SudoVerifyResponseDto(
                    IsActive: true,
                    SudoToken: "sudo_hmac_token_123",
                    ExpiresAtUtc: expiresAt,
                    MethodUsed: "passkey",
                    ExpiresInSeconds: 900,
                    MandatoryFactorPolicy: "Any"
                )
            );

        var handler = new BiometricSudoVerifyHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            sudoService,
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand(
                credentialIdB64Url,
                "auth-data",
                clientDataJsonBase64,
                "sig"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Verified.Should().BeTrue();
        result.Value.SudoToken.Should().Be("sudo_hmac_token_123");
        result.Value.MethodUsed.Should().Be("passkey");
        result.Value.ExpiresInSeconds.Should().Be(900);
        passkey.SignatureCounter.Should().Be(6);
        passkey.IsBackedUp.Should().BeTrue();
        passkey.LastUsedAt.Should().NotBeNull();
        await sudoService
            .Received(1)
            .ResetFailedAttemptsAsync(adminId, Arg.Any<CancellationToken>());
        await sudoService
            .Received(1)
            .IssueElevationTicketAsync(adminId, "passkey", Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldEvictCachedChallenge_AndConsumeAtomically_WhenChallengeWasCachedInMemory()
    {
        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "testadmin",
            IsActive = true,
            IsAccountActivated = true,
        };
        var credBytes = new byte[] { 1, 2, 3 };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = Convert.ToBase64String(credBytes),
            PublicKey = Convert.ToBase64String(new byte[] { 4, 5, 6 }),
            SignatureCounter = 0,
            DeviceName = "YubiKey",
        };

        _passkeyRepository
            .GetByCredentialIdAsync(passkey.CredentialId, Arg.Any<CancellationToken>())
            .Returns(passkey);
        _adminRepository
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeBytes = new byte[] { 14, 15, 16 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var dbChallengeId = Guid.NewGuid();
        var (b64Url, _, _) = WebAuthnChallengeHelper.NormalizeChallengeVariations(challengeString);

        var cache = new MemoryCache(new MemoryCacheOptions());
        var cached = new CachedWebAuthnChallenge(
            adminId,
            challengeBytes,
            "authentication",
            DateTime.UtcNow.AddMinutes(5),
            dbChallengeId
        );
        cache.Set($"passkey_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));

        var dbChallenge = new WebAuthnChallenge
        {
            Id = dbChallengeId,
            AdminId = adminId,
            Challenge = b64Url,
            CeremonyType = "authentication",
            OptionsJson = "{\"rpId\":\"localhost\"}",
            Origin = "http://localhost:3000",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = true,
            ModifiedAt = DateTime.UtcNow,
        };

        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{b64Url}\",\"origin\":\"http://localhost:3000\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .ConsumeAtomicallyAsync(
                b64Url,
                "authentication",
                null,
                "http://localhost:3000",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(dbChallenge);

        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                dbChallenge.OptionsJson!,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                "http://localhost:3000",
                Arg.Any<CancellationToken>()
            )
            .Returns(new PasskeyAssertionVerificationResult(credBytes, 1u, null, true));

        var tokenData = new TokenGenerationModel(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: null,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService.ExtractTokenData(admin).Returns(tokenData);

        _jwtService
            .GenerateAdminToken(adminId, "testadmin", null, "", false)
            .Returns("access-token-123");
        _jwtService.GenerateRefreshToken().Returns("refresh-token-123");

        var userResponse = new UserResponse(
            Id: "admin-id",
            Username: "testadmin",
            FirstName: "Test",
            LastName: "Admin",
            PhoneNumber: null,
            Email: "admin@example.test",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null,
            Notes: null,
            Roles: new List<UserRoleResponse>(),
            Permissions: new List<string>(),
            TenantId: null,
            TenantName: null,
            IsSuperAdmin: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
        _mapper.Map<UserResponse>(admin).Returns(userResponse);

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions,
            cache
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                passkey.CredentialId,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "My Phone",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        cache.TryGetValue($"passkey_challenge:{b64Url}", out _).Should().BeFalse();
        await _challengeRepository
            .Received(1)
            .ConsumeAtomicallyAsync(
                b64Url,
                "authentication",
                null,
                "http://localhost:3000",
                null,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldFail_WhenPasskeyBelongsToAnotherAdmin()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.IsAdmin.Returns(true);

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .EnsureNotLockedOutAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sudoService
            .RecordFailedAttemptAsync(adminId, "passkey", Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure(
                    Error.Unauthorized(ErrorCodes.InvalidCredentials, "Invalid passkey.")
                )
            );

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 21, 22, 23, 24 });
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "sudo",
                adminId,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    Challenge = challengeB64Url,
                    CeremonyType = "sudo",
                    OptionsJson = "{\"rpId\":\"localhost\"}",
                }
            );

        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = Guid.NewGuid(),
            CredentialId = "other-cred",
            PublicKey = "other-key",
            DeviceName = "Alien YubiKey",
        };
        _passkeyRepository
            .GetByCredentialIdAsync("other-cred", Arg.Any<CancellationToken>())
            .Returns(passkey);

        var handler = new BiometricSudoVerifyHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            sudoService,
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand("other-cred", "auth-data", clientDataJsonBase64, "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await sudoService
            .Received(1)
            .RecordFailedAttemptAsync(adminId, "passkey", Arg.Any<CancellationToken>());
        await sudoService
            .DidNotReceive()
            .IssueElevationTicketAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("AQIDBA==", new byte[] { 1, 2, 3, 4 })]
    [InlineData("AQIDBA", new byte[] { 1, 2, 3, 4 })]
    [InlineData("-_3-", new byte[] { 0xfb, 0xfd, 0xfe })]
    [InlineData("+/3+", new byte[] { 0xfb, 0xfd, 0xfe })]
    public void FromBase64Url_ShouldDecodeStandardAndUrlSafeBase64(string input, byte[] expected)
    {
        var result = WebAuthnChallengeHelper.FromBase64Url(input);
        result.Should().Equal(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("A")] // length % 4 == 1 (invalid)
    [InlineData("!!invalid!!")]
    public void FromBase64Url_ShouldGracefullyHandleInvalidInput(string? input)
    {
        var result = WebAuthnChallengeHelper.FromBase64Url(input);
        result.Should().BeEmpty();
    }

    [Fact]
    public void NormalizeChallengeVariations_ShouldHandleNullAndEmptyGracefully()
    {
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(null);
        b64Url.Should().BeEmpty();
        padded.Should().BeEmpty();
        raw.Should().BeEmpty();
    }

    [Fact]
    public void NormalizeChallengeVariations_ShouldProduceBidirectionalRepresentations()
    {
        var rawB64 = "ab+c/d==";
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(rawB64);
        b64Url.Should().Be("ab-c_d");
        padded.Should().Be("ab+c/d==");
        raw.Should().Be("ab+c/d==");
    }

    [Theory]
    [InlineData(
        "00000000-0000-0000-0000-000000000000",
        null,
        "Passkey (Privacy / All-Zero AAGUID)"
    )]
    [InlineData("6028b017-b1d4-4c02-b4b3-afcdafc96bb2", null, "Windows Hello")]
    [InlineData(null, "YubiKey 5C NFC", "YubiKey Hardware Token")]
    [InlineData(null, "MacBook Pro Touch ID", "Apple Touch ID")]
    [InlineData(null, "Unknown Key", "FIDO2 Authenticator")]
    public void DetectModelName_ShouldIdentifyAuthenticatorsCorrectly(
        string? aaguid,
        string? deviceName,
        string expected
    )
    {
        var model = WebAuthnChallengeHelper.DetectModelName(aaguid, deviceName);
        model.Should().Be(expected);
    }

    [Fact]
    public async Task BeginAuthentication_ShouldResolveTenantAdmin_WhenTenantIdIsOmitted()
    {
        var tenantAdminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var tenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = tenantAdminId,
            Username = "ahly.admin",
            Email = "ahly.admin@scripe-dev.local",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsDeleted = false,
        };
        var credBytes = new byte[] { 10, 11, 12 };
        _adminRepository
            .FindByIdentifierAcrossTenantsAsync(
                "ahly.admin@scripe-dev.local",
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantAdmin]);
        _passkeyRepository
            .GetByAdminIdAsync(tenantAdminId, Arg.Any<CancellationToken>())
            .Returns([
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = tenantAdminId,
                    CredentialId = WebAuthnChallengeHelper.ToBase64Url(credBytes),
                    PublicKey = "pub",
                    DeviceName = "Al-Ahly YubiKey",
                    Transports = "usb",
                },
            ]);
        _webAuthnService
            .BeginAuthenticationWithOptionsAsync(
                Arg.Any<IReadOnlyList<(byte[], string?)>?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAuthenticationBeginResult(
                    new AuthenticationOptionsDto("localhost", 60000, "required"),
                    new byte[] { 99, 98, 97 },
                    "{\"rpId\":\"localhost\"}",
                    "http://localhost:3000"
                )
            );

        _idEncryptionService.TryDecrypt("tenant-1").Returns(Guid.Empty);

        var handler = new BeginPasskeyAuthenticationHandler(
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyAuthenticationHandler>>(),
            idEncryption: _idEncryptionService
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand("ahly.admin@scripe-dev.local", TenantId: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AllowCredentials.Should().HaveCount(1);
        result
            .Value.AllowCredentials![0]
            .Id.Should()
            .Be(WebAuthnChallengeHelper.ToBase64Url(credBytes));
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c =>
                    c.AdminId == tenantAdminId && c.CeremonyType == "authentication"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BeginAuthentication_ShouldKeepAllowedCredentialsNull_WhenMultipleWorkspacesMatchWithoutTenantId()
    {
        var adminA = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "shared.admin",
            Email = "shared.admin@scripe-dev.local",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsAccountActivated = true,
            IsDeleted = false,
        };
        var adminB = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "shared.admin",
            Email = "shared.admin@scripe-dev.local",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsAccountActivated = true,
            IsDeleted = false,
        };

        _adminRepository
            .FindByIdentifierAcrossTenantsAsync("shared.admin", Arg.Any<CancellationToken>())
            .Returns([adminA, adminB]);

        _webAuthnService
            .BeginAuthenticationWithOptionsAsync(
                null,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAuthenticationBeginResult(
                    new AuthenticationOptionsDto("localhost", 60000, "required"),
                    new byte[] { 77, 88, 99 },
                    "{\"rpId\":\"localhost\"}",
                    "http://localhost:3000"
                )
            );

        _idEncryptionService.TryDecrypt("tenant-1").Returns(Guid.Empty);

        var handler = new BeginPasskeyAuthenticationHandler(
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyAuthenticationHandler>>(),
            idEncryption: _idEncryptionService
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand("shared.admin", TenantId: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AllowCredentials.Should().BeNull();
        await _passkeyRepository
            .DidNotReceive()
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c =>
                    c.AdminId == null && c.CeremonyType == "authentication"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldFail_WhenChallengeHasNoOptionsJson()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.IsAdmin.Returns(true);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 15, 25, 35, 45 });
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .EnsureNotLockedOutAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "sudo",
                adminId,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    Challenge = challengeB64Url,
                    AdminId = adminId,
                    CeremonyType = "sudo",
                    OptionsJson = null,
                }
            );

        var handler = new BiometricSudoVerifyHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            sudoService,
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand("cred-id", "auth-data", clientDataJsonBase64, "sig"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await sudoService
            .DidNotReceive()
            .IssueElevationTicketAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldReturnUnauthorizedSessionContextMissing_WhenTicketIssuanceLacksSessionClaim()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);
        _currentUser.IsAdmin.Returns(true);

        var credentialIdBytes = new byte[] { 21, 22, 23 };
        var credentialIdB64Url = WebAuthnChallengeHelper.ToBase64Url(credentialIdBytes);
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = credentialIdB64Url,
            PublicKey = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 24, 25, 26 }),
            DeviceName = "Security Key",
            SignatureCounter = 1,
        };
        _passkeyRepository
            .GetByCredentialIdAsync(credentialIdB64Url, Arg.Any<CancellationToken>())
            .Returns(passkey);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 31, 32, 33, 34 });
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "sudo",
                adminId,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    Challenge = challengeB64Url,
                    AdminId = adminId,
                    CeremonyType = "sudo",
                    OptionsJson = "{\"rpId\":\"localhost\"}",
                }
            );

        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                1,
                "auth-data",
                clientDataJsonBase64,
                "sig",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[]?, CancellationToken, Task<bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PasskeyAssertionVerificationResult(credentialIdBytes, 2u, null, false));

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .EnsureNotLockedOutAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sudoService
            .IssueElevationTicketAsync(adminId, "passkey", Arg.Any<CancellationToken>())
            .Returns<SudoVerifyResponseDto>(_ =>
                throw new InvalidOperationException(
                    "Cannot issue a session-bound Sudo ticket without an active 'sid' or 'jti' session claim."
                )
            );

        var handler = new BiometricSudoVerifyHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            sudoService,
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand(
                credentialIdB64Url,
                "auth-data",
                clientDataJsonBase64,
                "sig"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.SessionContextMissing");
        await sudoService
            .DidNotReceive()
            .RecordFailedAttemptAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tampered-token")]
    public async Task CompleteRegistration_ShouldRejectStrippedOrMismatchedChallengeToken_WhenServerStoredToken(
        string? suppliedToken
    )
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 51, 52, 53, 54 });
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.create\",\"challenge\":\"{challengeB64Url}\",\"origin\":\"http://localhost:3000\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "registration",
                adminId,
                "http://localhost:3000",
                string.IsNullOrWhiteSpace(suppliedToken) ? null : suppliedToken.Trim(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    Challenge = challengeB64Url,
                    CeremonyType = "registration",
                    ChallengeToken = "expected-reg-token",
                    OptionsJson = "{\"rp\":{\"id\":\"localhost\"}}",
                    Origin = "http://localhost:3000",
                }
            );

        var handler = new CompletePasskeyRegistrationHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _auditService,
            _idEncryptionService,
            Substitute.For<ILogger<CompletePasskeyRegistrationHandler>>()
        );

        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "attestation-base64",
                clientDataJsonBase64,
                "Device",
                ChallengeToken: suppliedToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _passkeyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<UserPasskey>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tampered-token")]
    public async Task VerifyAuthentication_ShouldRejectStrippedOrMismatchedChallengeToken_WhenServerStoredToken(
        string? suppliedToken
    )
    {
        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 61, 62, 63, 64 });
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\",\"origin\":\"http://localhost:3000\"}}"
            )
        );

        _challengeRepository
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "authentication",
                null,
                "http://localhost:3000",
                string.IsNullOrWhiteSpace(suppliedToken) ? null : suppliedToken.Trim(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    Challenge = challengeB64Url,
                    CeremonyType = "authentication",
                    ChallengeToken = "expected-auth-token",
                    OptionsJson = "{\"rpId\":\"localhost\"}",
                    Origin = "http://localhost:3000",
                }
            );

        var handler = new VerifyPasskeyAuthenticationHandler(
            _adminRepository,
            _refreshTokenRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _jwtService,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            _securityOptions
        );

        var result = await handler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                "cred-1",
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw==",
                null,
                null,
                "Test Device",
                "127.0.0.1",
                ChallengeToken: suppliedToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await _passkeyRepository
            .DidNotReceive()
            .GetByCredentialIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
