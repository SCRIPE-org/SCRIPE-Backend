using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Passkey;

/// <summary>
/// Regression tests verifying passkey pre-assertion deleted/tenant health checks (<c>PK-02</c>)
/// and fail-fast biometric Sudo role/impersonation guards (<c>PK-03</c>).
/// </summary>
public sealed class PasskeyReRegistrationAndHealthTests
{
    [Fact]
    public async Task VerifyPasskeyAuthentication_ShouldRejectDeletedAdminAndSuspendedTenant_BeforeAssertionOrCounterMutation()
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
        var passkey = new AdminPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = "Y3JlZC0x",
            PublicKey = "cHViLTE=",
            SignatureCounter = 7,
        };
        var admin = new Admin
        {
            Id = adminId,
            Username = "pk.health",
            TenantId = tenantId,
            IsActive = true,
            IsDeleted = true,
            IsAccountActivated = true,
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByCredentialIdAsync("Y3JlZC0x", Arg.Any<CancellationToken>()).Returns(passkey);
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        challengeRepo
            .ConsumeAtomicallyAsync("Y2hhbGxlbmdl", "authentication", null, Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(challenge);
        var webAuthn = Substitute.For<IWebAuthnService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var handler = new VerifyPasskeyAuthenticationHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            passkeyRepo,
            challengeRepo,
            uow,
            webAuthn,
            Substitute.For<IJwtService>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IMapper>(),
            l,
            Substitute.For<ILogger<VerifyPasskeyAuthenticationHandler>>(),
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions())
        );

        var clientDataB64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes("{\"type\":\"webauthn.get\",\"challenge\":\"Y2hhbGxlbmdl\"}")
        );
        var cmd = new VerifyPasskeyAuthenticationCommand(
            "Y3JlZC0x",
            "YXV0aA==",
            clientDataB64,
            "c2ln",
            null,
            null,
            "Device",
            "127.0.0.1"
        );

        var deletedRes = await handler.Handle(cmd, CancellationToken.None);
        deletedRes.IsFailure.Should().BeTrue();
        deletedRes.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);

        // Active admin but suspended tenant must also fail before cryptographic verification or counter save
        admin.IsDeleted = false;
        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Code = "susp",
                        Name = "Susp",
                        IsActive = true,
                        IsSuspended = true,
                    },
                }
            );

        var suspendedRes = await handler.Handle(cmd, CancellationToken.None);
        suspendedRes.IsFailure.Should().BeTrue();
        suspendedRes.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);

        passkey.SignatureCounter.Should().Be(7);
        await webAuthn.DidNotReceiveWithAnyArgs().VerifyAssertionAsync(default!, default!, default!, default, default!, default!, default!);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false, ErrorCodes.Forbidden)]
    [InlineData(true, true, ErrorCodes.ImpersonationWriteForbidden)]
    public async Task BiometricSudoVerify_ShouldFailFastBeforeLockoutOrChallengeConsumption_WhenNotAdminOrImpersonating(
        bool isAdmin,
        bool isImpersonating,
        string expectedErrorCode
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.IsAdmin.Returns(isAdmin);
        currentUser.IsImpersonating.Returns(isImpersonating);

        var sudo = Substitute.For<ISudoService>();
        var challenges = Substitute.For<IWebAuthnChallengeRepository>();

        var handler = new BiometricSudoVerifyHandler(
            currentUser,
            Substitute.For<IAdminPasskeyRepository>(),
            challenges,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            sudo,
            Substitute.For<IAuditService>(),
            Substitute.For<ILogger<BiometricSudoVerifyHandler>>()
        );

        var result = await handler.Handle(
            new BiometricSudoVerifyCommand("cred", "auth", "client", "sig"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(expectedErrorCode);
        await sudo.DidNotReceiveWithAnyArgs().EnsureNotLockedOutAsync(default, default);
        await challenges.DidNotReceiveWithAnyArgs().ConsumeAtomicallyAsync(default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task CompletePasskeyRegistration_ShouldLockPriorSudoTickets_AfterPersistingPasskey()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 9, 8, 7, 6 });
        var optionsJson = "{\"challenge\":\"CQgiBg\",\"authenticatorSelection\":{\"authenticatorAttachment\":\"platform\"}}";
        var clientDataJsonBase64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{{\"type\":\"webauthn.create\",\"challenge\":\"{challengeB64Url}\",\"origin\":\"http://localhost:3000\"}}")
        );

        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        challengeRepo
            .ConsumeAtomicallyAsync(challengeB64Url, "registration", adminId, "http://localhost:3000", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    Challenge = challengeB64Url,
                    AdminId = adminId,
                    CeremonyType = "registration",
                    OptionsJson = optionsJson,
                    Origin = "http://localhost:3000",
                }
            );

        var webAuthn = Substitute.For<IWebAuthnService>();
        webAuthn
            .CompleteRegistrationWithOptionsAsync(
                optionsJson,
                Arg.Any<byte[]?>(),
                "att",
                clientDataJsonBase64,
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<Func<byte[], CancellationToken, Task<bool>>>(),
                "http://localhost:3000",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAttestationVerificationResult(
                    CredentialId: new byte[] { 1, 2, 3 },
                    PublicKey: new byte[] { 4, 5, 6 },
                    SignCount: 1u,
                    IsDiscoverable: true,
                    AaGuid: Guid.Empty,
                    AttestationType: "none",
                    DeviceType: "MultiDevice",
                    IsBackedUp: true,
                    Transports: ["internal"]
                )
            );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc-pk");
        var sudo = Substitute.For<ISudoService>();

        var handler = new CompletePasskeyRegistrationHandler(
            currentUser,
            Substitute.For<IAdminPasskeyRepository>(),
            challengeRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            webAuthn,
            Substitute.For<IAuditService>(),
            idEnc,
            Substitute.For<ILogger<CompletePasskeyRegistrationHandler>>(),
            sudoService: sudo
        );

        var res = await handler.Handle(
            new CompletePasskeyRegistrationCommand("att", clientDataJsonBase64, "Laptop"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await sudo.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());
    }
}
