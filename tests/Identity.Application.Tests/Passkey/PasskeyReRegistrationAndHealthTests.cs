using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.Options;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Passkey;

/// <summary>
/// Regression tests verifying passkey re-registration (<c>PK-01</c>),
/// pre-assertion deleted/tenant health checks (<c>PK-02</c>),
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
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            CredentialId = "Y3JlZC0x",
            PublicKey = "cHViLTE=",
            SignatureCounter = 7,
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "pk.health",
            TenantId = tenantId,
            IsActive = true,
            IsDeleted = true,
            IsAccountActivated = true,
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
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

        // Even when inline admin.Tenant is populated and active, GetWithRolesAsync is still invoked
        // and any suspended tenant on the authoritative graph rejects before assertion or counter mutation.
        admin.IsDeleted = false;
        admin.Tenant = new Tenant
        {
            Id = tenantId,
            Code = "act",
            Name = "Act",
            IsActive = true,
            IsSuspended = false,
        };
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

        await adminRepo.Received(1).GetWithRolesAsync(adminId, Arg.Any<CancellationToken>());
        passkey.SignatureCounter.Should().Be(7);
        await webAuthn
            .DidNotReceiveWithAnyArgs()
            .VerifyAssertionAsync(
                default!,
                default!,
                default!,
                default,
                default!,
                default!,
                default!
            );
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
        await challenges
            .DidNotReceiveWithAnyArgs()
            .ConsumeAtomicallyAsync(default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task CompletePasskeyRegistration_ShouldLockPriorSudoTickets_AfterPersistingPasskey()
    {
        var adminId = Guid.NewGuid();
        var (handler, challengeB64Url, sudo) = CreateRegistrationHandler(
            adminId,
            "{\"challenge\":\"CQgiBg\",\"authenticatorSelection\":{\"authenticatorAttachment\":\"platform\"}}",
            "http://localhost:3000",
            new byte[] { 1, 2, 3 }
        );

        var clientDataJsonBase64 = EncodeClientData(
            "webauthn.create",
            challengeB64Url,
            "http://localhost:3000"
        );
        var res = await handler.Handle(
            new CompletePasskeyRegistrationCommand("att", clientDataJsonBase64, "Laptop"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await sudo.Received(1).LockAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompletePasskeyRegistration_ShouldAllowReRegisteringSoftDeletedCredential_AndCaptureRpIdAndOrigin()
    {
        var adminId = Guid.NewGuid();
        var credentialBytes = new byte[] { 11, 22, 33, 44 };
        var credentialIdB64Url = WebAuthnChallengeHelper.ToBase64Url(credentialBytes);
        var dbName = $"pk-rereg-{Guid.NewGuid():N}";

        await using var db = IdentityTestDbContextFactory.Create(null, dbName);
        db.AdminPasskeys.Add(
            new UserPasskey
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                CredentialId = credentialIdB64Url,
                PublicKey = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 7, 8, 9 }),
                DeviceName = "Old Laptop",
                IsDeleted = true,
                DeletedAt = DateTime.UtcNow.AddMinutes(-10),
            }
        );
        await db.SaveChangesAsync();

        var (handler, challengeB64Url, _) = CreateRegistrationHandler(
            adminId,
            "{\"challenge\":\"CQgiBg\",\"rp\":{\"id\":\"admin.scripe.org\"},\"authenticatorSelection\":{\"authenticatorAttachment\":\"platform\"}}",
            "https://admin.scripe.org",
            credentialBytes,
            new AdminPasskeyRepository(db),
            new IdentityUnitOfWork(db),
            verifyUniquenessCallback: true
        );

        var clientDataJsonBase64 = EncodeClientData(
            "webauthn.create",
            challengeB64Url,
            "https://admin.scripe.org"
        );
        var res = await handler.Handle(
            new CompletePasskeyRegistrationCommand("att", clientDataJsonBase64, "New Laptop"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await using var verifyDb = IdentityTestDbContextFactory.Create(null, dbName);
        var allRows = await verifyDb
            .AdminPasskeys.IgnoreQueryFilters()
            .Where(p => p.CredentialId == credentialIdB64Url)
            .ToListAsync();
        allRows.Count.Should().Be(2);
        var active = allRows.Single(p => !p.IsDeleted);
        active.DeviceName.Should().Be("New Laptop");
        active.RpId.Should().Be("admin.scripe.org");
        active.RegistrationOrigin.Should().Be("https://admin.scripe.org");
        active.AttachmentMode.Should().Be("platform");
    }

    private static string EncodeClientData(string type, string challenge, string origin) =>
        Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"{type}\",\"challenge\":\"{challenge}\",\"origin\":\"{origin}\"}}"
            )
        );

    private static (
        CompletePasskeyRegistrationHandler Handler,
        string ChallengeB64Url,
        ISudoService Sudo
    ) CreateRegistrationHandler(
        Guid adminId,
        string optionsJson,
        string origin,
        byte[] credentialBytes,
        IAdminPasskeyRepository? passkeyRepo = null,
        IIdentityUnitOfWork? unitOfWork = null,
        bool verifyUniquenessCallback = false
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 9, 8, 7, 6 });
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        challengeRepo
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "registration",
                adminId,
                origin,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    Challenge = challengeB64Url,
                    AdminId = adminId,
                    CeremonyType = "registration",
                    OptionsJson = optionsJson,
                    Origin = origin,
                }
            );

        var webAuthn = Substitute.For<IWebAuthnService>();
        webAuthn
            .CompleteRegistrationWithOptionsAsync(
                optionsJson,
                Arg.Any<byte[]?>(),
                "att",
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<Func<byte[], CancellationToken, Task<bool>>>(),
                origin,
                Arg.Any<CancellationToken>()
            )
            .Returns(async ci =>
            {
                if (verifyUniquenessCallback)
                {
                    var isUnique = await ci.ArgAt<Func<byte[], CancellationToken, Task<bool>>>(5)(
                        credentialBytes,
                        CancellationToken.None
                    );
                    isUnique.Should().BeTrue();
                }

                return new PasskeyAttestationVerificationResult(
                    credentialBytes,
                    new byte[] { 4, 5, 6 },
                    1u,
                    true,
                    Guid.Empty,
                    "none",
                    "MultiDevice",
                    true,
                    ["internal"]
                );
            });

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc-pk");
        var sudo = Substitute.For<ISudoService>();
        var handler = new CompletePasskeyRegistrationHandler(
            currentUser,
            passkeyRepo ?? Substitute.For<IAdminPasskeyRepository>(),
            challengeRepo,
            unitOfWork ?? Substitute.For<IIdentityUnitOfWork>(),
            webAuthn,
            Substitute.For<IAuditService>(),
            idEnc,
            Substitute.For<ILogger<CompletePasskeyRegistrationHandler>>(),
            sudoService: sudo
        );
        return (handler, challengeB64Url, sudo);
    }
}
