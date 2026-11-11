using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Admin;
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
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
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
        var admin = new Admin
        {
            Id = adminId,
            Username = "testadmin",
            FirstName = "Test",
            LastName = "Admin",
        };
        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passkeyRepository
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new List<AdminPasskey>());

        var dummyChallenge = new byte[] { 1, 2, 3, 4 };
        var dummyRegOptions = new RegistrationOptionsDto(
            RpId: "localhost",
            RpName: "SCRIPE",
            PubKeyCredParams: new List<PublicKeyCredentialParam>(),
            Timeout: 60000,
            Attestation: "none",
            AuthenticatorSelection: new AuthenticatorSelection("preferred", "preferred", null)
        );
        _webAuthnService
            .BeginRegistrationAsync(
                adminId,
                admin.Username,
                "Test Admin",
                Arg.Any<IReadOnlyList<byte[]>>()
            )
            .Returns((dummyRegOptions, dummyChallenge));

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
            new BeginPasskeyRegistrationCommand("My Phone"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RpId.Should().Be("localhost");
        result.Value.Challenge.Should().Be(WebAuthnChallengeHelper.ToBase64Url(dummyChallenge));
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c =>
                    c.AdminId == adminId && c.Challenge == Convert.ToBase64String(dummyChallenge)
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
        var challengeString = Convert.ToBase64String(challengeBytes);
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeString,
            AdminId = adminId,
            CeremonyType = "registration",
        };

        // Create client data json containing the challenge
        var clientDataJson =
            $"{{\"type\":\"webauthn.create\",\"challenge\":\"{challengeString.Replace('+', '-').Replace('/', '_').TrimEnd('=')}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .GetByChallengeAsync(challengeString, "registration", Arg.Any<CancellationToken>())
            .Returns(challenge);

        var credentialId = new byte[] { 10, 20, 30 };
        var publicKey = new byte[] { 40, 50, 60 };
        _webAuthnService
            .CompleteRegistrationAsync(
                Arg.Any<byte[]>(),
                "attestation-base64",
                clientDataJsonBase64
            )
            .Returns((credentialId, publicKey, 1u, true));

        _passkeyRepository
            .CredentialExistsAsync(
                Convert.ToBase64String(credentialId),
                Arg.Any<CancellationToken>()
            )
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
                "usb"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DeviceName.Should().Be("My Laptop");
        result.Value.PasskeyId.Should().Be("encrypted-id");
        await _passkeyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<AdminPasskey>(p =>
                    p.AdminId == adminId && p.DeviceName == "My Laptop" && p.Transports == "usb"
                ),
                Arg.Any<CancellationToken>()
            );
        await _challengeRepository
            .Received(1)
            .MarkAsUsedAsync(challenge.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_ShouldMarkChallengeAsUsed_WhenRetrievedFromMemoryCacheWithChallengeId()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var challengeBytes = new byte[] { 1, 2, 3, 4, 5 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var clientDataJson =
            $"{{\"type\":\"webauthn.create\",\"challenge\":\"{challengeString.Replace('+', '-').Replace('/', '_').TrimEnd('=')}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        var dbChallengeId = Guid.NewGuid();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(challengeString);

        var cached = new CachedWebAuthnChallenge(
            adminId,
            challengeBytes,
            "registration",
            DateTime.UtcNow.AddMinutes(5),
            dbChallengeId
        );
        cache.Set($"passkey_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));

        // DB challenge lookup returns null (simulating cache-only or pending write)
        _challengeRepository
            .GetByChallengeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((WebAuthnChallenge?)null);

        var credentialId = new byte[] { 10, 20, 30 };
        var publicKey = new byte[] { 40, 50, 60 };
        _webAuthnService
            .CompleteRegistrationAsync(
                Arg.Any<byte[]>(),
                "attestation-base64",
                clientDataJsonBase64
            )
            .Returns((credentialId, publicKey, 1u, true));

        _passkeyRepository
            .CredentialExistsAsync(
                Convert.ToBase64String(credentialId),
                Arg.Any<CancellationToken>()
            )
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

        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "attestation-base64",
                clientDataJsonBase64,
                "Cache Laptop",
                "internal"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _challengeRepository
            .Received(1)
            .MarkAsUsedAsync(dbChallengeId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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
            .BeginAuthenticationAsync(Arg.Any<IReadOnlyList<(byte[], string?)>>())
            .Returns((dummyAuthOptions, dummyChallenge));

        var handler = new BeginPasskeyAuthenticationHandler(
            _adminRepository,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            Substitute.For<ILogger<BeginPasskeyAuthenticationHandler>>()
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand("testadmin", "tenant-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RpId.Should().Be("localhost");
        result.Value.Challenge.Should().Be(WebAuthnChallengeHelper.ToBase64Url(dummyChallenge));
        await _challengeRepository
            .Received(1)
            .AddAsync(
                Arg.Is<WebAuthnChallenge>(c => c.CeremonyType == "authentication"),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldIssueTokens_WhenAssertionIsValid()
    {
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "testadmin",
            IsActive = true,
            IsAccountActivated = true,
        };
        var passkey = new AdminPasskey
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
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeBytes = new byte[] { 14, 15, 16 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeString,
            CeremonyType = "authentication",
        };

        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeString.Replace('+', '-').Replace('/', '_').TrimEnd('=')}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .GetByChallengeAsync(challengeString, "authentication", Arg.Any<CancellationToken>())
            .Returns(challenge);

        _webAuthnService
            .VerifyAssertionAsync(
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw=="
            )
            .Returns((Convert.FromBase64String(passkey.CredentialId), 1u, (byte[]?)null));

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

        var userResponse = new AdminResponse(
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
            Roles: new List<AdminRoleResponse>(),
            Permissions: new List<string>(),
            TenantId: null,
            TenantName: null,
            IsSuperAdmin: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
        _mapper.Map<AdminResponse>(admin).Returns(userResponse);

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
        await _challengeRepository
            .Received(1)
            .MarkAsUsedAsync(challenge.Id, Arg.Any<CancellationToken>());
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.AdminId == adminId && rt.Token == "refresh-token-123"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Regression test for SF-2: passkey login must not issue a session for an admin who has
    /// 2FA enabled — the assertion only proves user presence (not user verification), so it
    /// cannot stand in for the account's own second factor. Should return the same Requires2FA
    /// challenge password/phone-OTP login return, while still persisting the signature-counter
    /// and challenge-consumed updates (replay/clone protection).
    /// </summary>
    [Fact]
    public async Task VerifyAuthentication_ShouldReturnRequires2FA_AndNotIssueTokens_WhenAdminHasTwoFactorEnabled()
    {
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "mfa-admin",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };
        var passkey = new AdminPasskey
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
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeBytes = new byte[] { 27, 28, 29 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeString,
            CeremonyType = "authentication",
        };

        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeString.Replace('+', '-').Replace('/', '_').TrimEnd('=')}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .GetByChallengeAsync(challengeString, "authentication", Arg.Any<CancellationToken>())
            .Returns(challenge);

        _webAuthnService
            .VerifyAssertionAsync(
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw=="
            )
            .Returns((Convert.FromBase64String(passkey.CredentialId), 1u, (byte[]?)null));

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
            .MarkAsUsedAsync(challenge.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
    }

    [Fact]
    public async Task ListPasskeys_ShouldReturnPasskeys()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var passkeys = new List<AdminPasskey>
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
        _currentUser.Id.Returns(adminId);

        var passkey = new AdminPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            DeviceName = "Old Name",
        };
        _passkeyRepository.GetByIdAsync(passkeyId, Arg.Any<CancellationToken>()).Returns(passkey);

        var handler = new RenamePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            _unitOfWork,
            _localizer,
            Substitute.For<ILogger<RenamePasskeyHandler>>()
        );

        var result = await handler.Handle(
            new RenamePasskeyCommand(passkeyId, "New Name"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        passkey.DeviceName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemovePasskey_ShouldDeletePasskey_WhenOwnerRequests()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var passkey = new AdminPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            DeviceName = "Touch ID",
        };
        _passkeyRepository.GetByIdAsync(passkeyId, Arg.Any<CancellationToken>()).Returns(passkey);

        var handler = new RemovePasskeyHandler(
            _currentUser,
            _passkeyRepository,
            _unitOfWork,
            _auditService,
            _localizer,
            Substitute.For<ILogger<RemovePasskeyHandler>>()
        );

        var result = await handler.Handle(
            new RemovePasskeyCommand(passkeyId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _passkeyRepository.Received(1).Delete(passkey);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldIssueSudoToken_WhenAssertionIsValid()
    {
        var adminId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var credentialIdBytes = new byte[] { 1, 2, 3 };
        var publicKeyBytes = new byte[] { 4, 5, 6 };
        var credentialIdBase64 = Convert.ToBase64String(credentialIdBytes);
        var passkey = new AdminPasskey
        {
            Id = passkeyId,
            AdminId = adminId,
            CredentialId = credentialIdBase64,
            PublicKey = Convert.ToBase64String(publicKeyBytes),
            DeviceName = "MacBook Pro Touch ID",
            SignatureCounter = 5,
        };
        _passkeyRepository
            .GetByCredentialIdAsync(credentialIdBase64, Arg.Any<CancellationToken>())
            .Returns(passkey);

        var challengeBytes = new byte[] { 10, 20, 30, 40 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var challenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = challengeString,
            AdminId = adminId,
            CeremonyType = "authentication",
        };
        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeString.Replace('+', '-').Replace('/', '_').TrimEnd('=')}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        _challengeRepository
            .GetByChallengeAsync(challengeString, "authentication", Arg.Any<CancellationToken>())
            .Returns(challenge);

        _webAuthnService
            .VerifyAssertionAsync(
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                5,
                "auth-data",
                clientDataJsonBase64,
                "sig"
            )
            .Returns((credentialIdBytes, 6u, (byte[]?)null));

        var handler = new BiometricSudoVerifyHandler(
            _currentUser,
            _passkeyRepository,
            _challengeRepository,
            _unitOfWork,
            _webAuthnService,
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand(
                credentialIdBase64,
                "auth-data",
                clientDataJsonBase64,
                "sig"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Verified.Should().BeTrue();
        result.Value.SudoToken.Should().StartWith("sudo_");
        result.Value.ExpiresInSeconds.Should().BeGreaterThan(0);
        passkey.SignatureCounter.Should().Be(6);
        passkey.LastUsedAt.Should().NotBeNull();
        await _challengeRepository
            .Received(1)
            .MarkAsUsedAsync(challenge.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyAuthentication_ShouldMarkChallengeAsUsed_WhenRetrievedFromMemoryCacheWithChallengeId()
    {
        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "testadmin",
            IsActive = true,
            IsAccountActivated = true,
        };
        var passkey = new AdminPasskey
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
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var challengeBytes = new byte[] { 14, 15, 16 };
        var challengeString = Convert.ToBase64String(challengeBytes);
        var dbChallengeId = Guid.NewGuid();
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(challengeString);

        var cache = new MemoryCache(new MemoryCacheOptions());
        var cached = new CachedWebAuthnChallenge(
            adminId,
            challengeBytes,
            "authentication",
            DateTime.UtcNow.AddMinutes(5),
            dbChallengeId
        );
        cache.Set($"passkey_challenge:{b64Url}", cached, TimeSpan.FromMinutes(5));

        var clientDataJson =
            $"{{\"type\":\"webauthn.get\",\"challenge\":\"{b64Url}\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clientDataJson));

        // DB challenge lookup returns null (simulating cache hit before DB lookup)
        _challengeRepository
            .GetByChallengeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((WebAuthnChallenge?)null);

        _webAuthnService
            .VerifyAssertionAsync(
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                0,
                "YXV0aC1kYXRh",
                clientDataJsonBase64,
                "c2lnLTEyMw=="
            )
            .Returns((Convert.FromBase64String(passkey.CredentialId), 1u, (byte[]?)null));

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

        var userResponse = new AdminResponse(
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
            Roles: new List<AdminRoleResponse>(),
            Permissions: new List<string>(),
            TenantId: null,
            TenantName: null,
            IsSuperAdmin: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
        _mapper.Map<AdminResponse>(admin).Returns(userResponse);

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
        await _challengeRepository
            .Received(1)
            .MarkAsUsedAsync(dbChallengeId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldFail_WhenPasskeyBelongsToAnotherAdmin()
    {
        var adminId = Guid.NewGuid();
        _currentUser.Id.Returns(adminId);

        var passkey = new AdminPasskey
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
            _auditService,
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand("other-cred", "auth-data", "client-data", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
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
    [InlineData("00000000-0000-0000-0000-000000000000", null, "Platform Authenticator (System / Hello / Touch ID)")]
    [InlineData("6028b012-b13a-49b0-912b-ee0276ee14fb", null, "Apple Touch ID / Face ID")]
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
}
