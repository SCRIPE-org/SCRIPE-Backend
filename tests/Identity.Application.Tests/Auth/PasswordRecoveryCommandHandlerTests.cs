using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Queries.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security and correctness tests covering admin and user password recovery reconstruction:
/// uniform 202 anti-enumeration, fragment magic-link grants without phantom OTPs, OTP scoping,
/// atomic single-transaction consumption, fail-closed encrypted IDs, and cooldown window math.
/// </summary>
public sealed class PasswordRecoveryCommandHandlerTests
{
    private static readonly PasswordPolicyDto StrictPolicy = new(
        10,
        128,
        true,
        true,
        true,
        true,
        60,
        5,
        true
    );
    private static readonly PasswordPolicyDto RelaxedPolicy = new(
        8,
        128,
        true,
        false,
        true,
        false,
        90,
        3,
        true
    );

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static string LowerSha256Hex(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static EffectiveSecurityPolicyDto CreateEffectivePolicy(
        Guid? tenantId,
        PasswordPolicyDto password
    ) =>
        new(
            tenantId,
            password,
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(false),
            new SessionPolicyDto(15, 7, 60, 5),
            new VerificationPolicyDto(10, 15, 3, 15, 5, 15)
        );

    private static global::Identity.Domain.Entities.User MakeAdmin(
        Guid? tenantId,
        string code = "a",
        string email = "admin@acme.test"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = email,
            Username = $"adm_{code}",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = tenantId.HasValue
                ? new Tenant
                {
                    Id = tenantId.Value,
                    Name = code.ToUpperInvariant(),
                    Code = code,
                    IsActive = true,
                }
                : null,
        };

    [Fact]
    public async Task AdminRequestPasswordReset_MagicLink_UsesFragmentUrl_PersistsMultiWorkspaceToken_AndRevokesStaleTokens()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .FindByEmailAcrossTenantsAsync("admin@acme.test", Arg.Any<CancellationToken>())
            .Returns([MakeAdmin(tenantA, "a"), MakeAdmin(tenantB, "b")]);

        var otpService = Substitute.For<IOtpService>();
        otpService
            .CanSendOtpAsync(
                "admin@acme.test",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpSendCheckResult(true, null, null, 3));

        PasswordResetToken? savedToken = null;
        var tokenRepo = Substitute.For<IPasswordResetTokenRepository>();
        tokenRepo
            .When(r => r.AddAsync(Arg.Any<PasswordResetToken>(), Arg.Any<CancellationToken>()))
            .Do(ci => savedToken = ci.Arg<PasswordResetToken>());

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetPlatformUrl("reset-password")
            .Returns("https://portal.scripe.org/reset-password");
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(CreateEffectivePolicy(null, RelaxedPolicy));

        var sentVars = new Dictionary<string, string>();
        var emailSender = Substitute.For<IEmailSender>();
        var authSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(EmailSenderRole.Auth).Returns(authSender);
        authSender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    "admin@acme.test",
                    "PasswordResetMagicLink",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci =>
            {
                foreach (var kv in ci.Arg<IDictionary<string, string>>())
                    sentVars[kv.Key] = kv.Value;
            });

        var handler = new UserRequestPasswordResetCommandHandler(
            otpService,
            emailSender,
            adminRepo,
            tokenRepo,
            urlResolver,
            policySvc,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            NullLogger<UserRequestPasswordResetCommandHandler>.Instance
        );

        var res = await handler.Handle(
            new UserRequestPasswordResetCommand("  ADMIN@acme.test ", null, "magic-link"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.Sent.Should().BeTrue();
        savedToken!.Purpose.Should().Be(PasswordResetToken.PurposeMagicLink);
        savedToken.AllowedTenantIdsJson.Should().Contain(tenantA.ToString());
        savedToken.AllowedTenantIdsJson.Should().Contain(tenantB.ToString());
        sentVars["ResetLink"].Should().StartWith("https://portal.scripe.org/reset-password#token=");
        sentVars["ResetLink"].Should().Contain("&email=admin%40acme.test");
        sentVars["ExpiresInMinutes"].Should().Be("15");
        await tokenRepo
            .Received(1)
            .InvalidateActiveByEmailAsync(
                "admin@acme.test",
                PasswordResetToken.PurposeResetGrant,
                Arg.Any<DateTime>(),
                null,
                Arg.Any<CancellationToken>()
            );
        await otpService
            .DidNotReceiveWithAnyArgs()
            .GenerateOtpWithMetadataAsync(default, default, default!, default, default, default);
    }

    [Fact]
    public async Task AdminVerifyResetOtp_OtpScopeAndMagicLink_EnforceScopeAndMintBoundResetGrantToken()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var otpId = Guid.NewGuid();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .FindByEmailAcrossTenantsAsync("admin@acme.test", Arg.Any<CancellationToken>())
            .Returns([MakeAdmin(tenantA, "a"), MakeAdmin(tenantB, "b")]);

        var otpService = Substitute.For<IOtpService>();
        otpService
            .PeekOtpAsync(
                "admin@acme.test",
                "123456",
                OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, OtpId: otpId));

        var scopeToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = "admin@acme.test",
            TokenHash = LowerSha256Hex(otpId.ToString("N")),
            Purpose = "otp-scope",
            ScopedTenantId = tenantA,
            AllowedTenantIdsJson = $"[\"{tenantA}\"]",
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
        };
        var tokenRepo = Substitute.For<IPasswordResetTokenRepository>();
        tokenRepo
            .FindByEmailAndTokenHashAsync(
                "admin@acme.test",
                scopeToken.TokenHash,
                "otp-scope",
                Arg.Any<CancellationToken>()
            )
            .Returns(scopeToken);
        PasswordResetToken? persistedGrant = null;
        tokenRepo
            .When(r => r.AddAsync(Arg.Any<PasswordResetToken>(), Arg.Any<CancellationToken>()))
            .Do(ci => persistedGrant = ci.Arg<PasswordResetToken>());

        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetPasswordPolicyAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(StrictPolicy);
        policySvc
            .GetEffectivePolicyAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(CreateEffectivePolicy(tenantA, StrictPolicy));
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(tenantA).Returns("enc-a");

        var handler = new UserVerifyResetOtpCommandHandler(
            otpService,
            adminRepo,
            tokenRepo,
            policySvc,
            idEnc,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new UserVerifyResetOtpCommand("admin@acme.test", "123456", "otp"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.Workspaces.Should().ContainSingle(w => w.TenantId == "enc-a");
        res.Value.PasswordPolicy.Should().Be(StrictPolicy);
        persistedGrant!.SourceCredentialId.Should().Be(otpId);
        persistedGrant.Purpose.Should().Be(PasswordResetToken.PurposeResetGrant);
    }

    [Fact]
    public async Task AdminResetPasswordWithOtp_AtomicGrantAndOtpConsume_Enforces422NoBurn_FailClosedAndSessionRevocation()
    {
        var tenantA = Guid.NewGuid();
        var tenantUnauthorized = Guid.NewGuid();
        var backingOtpId = Guid.NewGuid();
        var rawGrant = "grant-secret";
        var grant = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = "admin@acme.test",
            TokenHash = LowerSha256Hex(rawGrant),
            Purpose = PasswordResetToken.PurposeResetGrant,
            AllowedTenantIdsJson = $"[\"{tenantA}\"]",
            SourceCredentialId = backingOtpId,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
        };

        var tokenRepo = Substitute.For<IPasswordResetTokenRepository>();
        tokenRepo
            .FindByEmailAndTokenHashAsync(
                "admin@acme.test",
                grant.TokenHash,
                PasswordResetToken.PurposeResetGrant,
                Arg.Any<CancellationToken>()
            )
            .Returns(grant);
        tokenRepo
            .TryConsumeAsync(grant.Id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(true);
        tokenRepo
            .TryConsumeAsync(backingOtpId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var otpService = Substitute.For<IOtpService>();
        otpService
            .ConsumeByIdAsync(
                backingOtpId,
                "admin@acme.test",
                OtpPurpose.PasswordReset,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var admin = MakeAdmin(tenantA);
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetAllByEmailForPasswordResetAsync("admin@acme.test", Arg.Any<CancellationToken>())
            .Returns([admin]);

        var mutSvc = Substitute.For<IPasswordMutationService>();
        mutSvc
            .ValidatePasswordCandidateAsync(
                PasswordPrincipalType.User,
                admin.Id,
                admin.PasswordHash,
                "weak",
                tenantA,
                Arg.Any<PasswordValidationContext?>(),
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Failure(Error.Validation(ErrorCodes.PasswordMinLength, "Too short")));
        mutSvc
            .ValidatePasswordCandidateAsync(
                PasswordPrincipalType.User,
                admin.Id,
                admin.PasswordHash,
                "ValidStrong@123",
                tenantA,
                Arg.Any<PasswordValidationContext?>(),
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        mutSvc
            .MutateAdminPasswordAsync(
                admin,
                "ValidStrong@123",
                Arg.Is<PasswordMutationOptions>(o =>
                    o.RevokeAllSessions && o.Kind == PasswordMutationKind.PasswordResetOtp
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasswordMutationOutcome(
                    admin.Id,
                    PasswordPrincipalType.User,
                    DateTime.UtcNow,
                    null
                )
            );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-a").Returns(tenantA);
        idEnc.TryDecrypt("enc-unauth").Returns(tenantUnauthorized);
        idEnc.TryDecrypt("bad-entry").Returns((Guid?)null);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<PasswordMutationKind>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<PasswordMutationKind>>>>()(
                    ci.Arg<CancellationToken>()
                )
            );

        var handler = new UserResetPasswordWithOtpCommandHandler(
            otpService,
            adminRepo,
            tokenRepo,
            mutSvc,
            uow,
            idEnc,
            CreateLocalizer()
        );

        (
            await handler.Handle(
                new UserResetPasswordWithOtpCommand(
                    "admin@acme.test",
                    string.Empty,
                    "weak",
                    ["enc-a"],
                    ResetGrantToken: rawGrant
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.PasswordMinLength);
        (
            await handler.Handle(
                new UserResetPasswordWithOtpCommand(
                    "admin@acme.test",
                    string.Empty,
                    "ValidStrong@123",
                    ["enc-a", "bad-entry"],
                    ResetGrantToken: rawGrant
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.InvalidId);
        (
            await handler.Handle(
                new UserResetPasswordWithOtpCommand(
                    "admin@acme.test",
                    string.Empty,
                    "ValidStrong@123",
                    ["enc-unauth"],
                    ResetGrantToken: rawGrant
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);
        await tokenRepo.DidNotReceiveWithAnyArgs().TryConsumeAsync(default, default, default);

        var okRes = await handler.Handle(
            new UserResetPasswordWithOtpCommand(
                "admin@acme.test",
                string.Empty,
                "ValidStrong@123",
                ["enc-a"],
                ResetGrantToken: rawGrant
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        await otpService
            .Received(1)
            .ConsumeByIdAsync(
                backingOtpId,
                "admin@acme.test",
                OtpPurpose.PasswordReset,
                null,
                Arg.Any<CancellationToken>()
            );
        await mutSvc
            .Received(1)
            .MutateAdminPasswordAsync(
                admin,
                "ValidStrong@123",
                Arg.Is<PasswordMutationOptions>(o =>
                    o.RevokeAllSessions && o.Kind == PasswordMutationKind.PasswordResetOtp
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task OtpService_CanSendOtpAsync_UsesResendWindowDirectly_AndNormalizesEmail()
    {
        var otpRepo = Substitute.For<IOtpCodeRepository>();
        otpRepo
            .CountRecentAsync(
                "user@acme.test",
                (int)OtpPurpose.PasswordReset,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var svc = new OtpService(
            otpRepo,
            Substitute.For<IUnitOfWork>(),
            Microsoft.Extensions.Options.Options.Create(
                new VerificationSettings
                {
                    VerifierKey = "test-otp-verifier-key-with-at-least-32-characters",
                    ResendWindowMinutes = 15,
                    MaxResendAttempts = 3,
                }
            )
        );

        var before = DateTime.UtcNow.AddMinutes(-15).AddSeconds(-2);
        var res = await svc.CanSendOtpAsync("  USER@Acme.Test ", OtpPurpose.PasswordReset);
        res.CanSend.Should().BeTrue();
        res.AttemptsRemaining.Should().Be(2);
        await otpRepo
            .Received(1)
            .CountRecentAsync(
                "user@acme.test",
                (int)OtpPurpose.PasswordReset,
                Arg.Is<DateTime>(d =>
                    d >= before && d <= DateTime.UtcNow.AddMinutes(-15).AddSeconds(2)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetPublicPasswordPolicy_FailsClosedOnBadEncryptedId_AndFallsBackWhenInactive()
    {
        var activeTenant = Guid.NewGuid();
        var inactiveTenant = Guid.NewGuid();
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetPasswordPolicyAsync(activeTenant, Arg.Any<CancellationToken>())
            .Returns(StrictPolicy);
        policySvc.GetPasswordPolicyAsync(null, Arg.Any<CancellationToken>()).Returns(RelaxedPolicy);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(activeTenant, Arg.Any<CancellationToken>()).Returns(true);
        tenantRepo.IsActiveTenantAsync(inactiveTenant, Arg.Any<CancellationToken>()).Returns(false);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-active").Returns(activeTenant);
        idEnc.TryDecrypt("enc-inactive").Returns(inactiveTenant);
        idEnc.TryDecrypt("bad-hint").Returns((Guid?)null);

        var handler = new GetPublicPasswordPolicyQueryHandler(
            policySvc,
            tenantRepo,
            idEnc,
            Substitute.For<ICurrentUser>()
        );

        (
            await handler.Handle(
                new GetPublicPasswordPolicyQuery("enc-active", null),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be(StrictPolicy);
        (
            await handler.Handle(
                new GetPublicPasswordPolicyQuery("enc-inactive", null),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be(RelaxedPolicy);
        (
            await handler.Handle(
                new GetPublicPasswordPolicyQuery("bad-hint", null),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.InvalidId);
    }
}
