using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for the highest-priority Identity
/// findings (recovery Batch 1): the 6 handlers reachable BEFORE authentication
/// completes -- login, password-reset request/completion, magic-link
/// request/verify, and 2FA verification. Each decrypted the client-supplied,
/// OPTIONAL `TenantId` with the THROWING <see cref="IIdEncryptionService.Decrypt"/>,
/// so a malformed/tampered/stale tenant hint on an unauthenticated request
/// produced an uncontrolled HTTP 500 -- before any credential check ever ran.
///
/// This is the same defect class fixed in CustomFields/Media, on public,
/// pre-authentication surface (see modules/Identity.md). The existing app design
/// already treats "tenant hint absent/invalid" as "proceed as an unscoped platform
/// request" (`if (tenantId == Guid.Empty) tenantId = null`) -- the fix preserves
/// that exact semantic, it just stops the malformed case from throwing before
/// reaching that branch.
///
/// Uses the REAL <see cref="IdEncryptionService"/>, not a mock -- a mock
/// configured to return the desired value only proves the mock, which is exactly
/// how this defect class shipped undetected everywhere else in the codebase.
/// </summary>
public sealed class IdentityPreAuthEncryptedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Microsoft.Extensions.Options.Options.Create(new IdEncryptionOptions())
    );

    public static TheoryData<string> BadTenantIds() =>
        new()
        {
            "not-a-valid-encrypted-payload!!", // malformed base64
            "undefined",
            "AAAA", // valid base64, invalid protected payload
        };

    private static ILocalizer Localizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        return l;
    }

    // ── AdminLoginCommandHandler ─────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task AdminLogin_MalformedTenantId_NotThrow(string badTenantId)
    {
        var handler = new UserLoginCommandHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            _realIdEncryption,
            Microsoft.Extensions.Options.Options.Create(
                new SecurityOptions { MaxFailedAttempts = 5, LockoutMinutes = 15 }
            ),
            Substitute.For<IAuditService>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITenantPasswordValidator>(),
            Substitute.For<IWorkspaceRepository>(),
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IRoleMenuItemRepository>(),
            Localizer(),
            Substitute.For<IMapper>(),
            Substitute.For<ILogger<UserLoginCommandHandler>>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IAccountSetupService>()
        );

        var command = new UserLoginCommand("someone", "pw", badTenantId, "device", "127.0.0.1");

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a malformed tenant hint on the PUBLIC login endpoint must not crash before credentials are even checked"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse(); // falls through to "not found" since no admin is mocked
    }

    // ── AdminRequestPasswordResetCommandHandler ──────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task AdminRequestPasswordReset_MalformedTenantId_NotThrow_StaysEnumerationSafe(
        string badTenantId
    )
    {
        var handler = new UserRequestPasswordResetCommandHandler(
            Substitute.For<IOtpService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IUserRepository>(),
            Substitute.For<IPasswordResetTokenRepository>(),
            Substitute.For<ITenantUrlResolver>(),
            Substitute.For<ISecurityPolicyService>(),
            _realIdEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ILogger<UserRequestPasswordResetCommandHandler>>()
        );

        var command = new UserRequestPasswordResetCommand("someone@example.com", badTenantId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
    }

    private static IPasswordMutationService CreateAdminResetMutationService(
        IUserRepository adminRepository,
        IIdentityUnitOfWork? unitOfWork = null,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IAccountRevocationCache? revocationCache = null,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null
    )
    {
        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("new-hash");

        var validator = Substitute.For<ITenantPasswordValidator>();
        validator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        validator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 0, false));

        return new PasswordMutationService(
            passwordHasher,
            validator,
            policyService,
            Substitute.For<IPasswordHistoryRepository>(),
            adminRepository,
            Substitute.For<ICustomerAccountRepository>(),
            refreshTokenRepository ?? Substitute.For<IRefreshTokenRepository>(),
            unitOfWork ?? Substitute.For<IIdentityUnitOfWork>(),
            revocationCache ?? Substitute.For<IAccountRevocationCache>(),
            auditHubSubscriptions ?? Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ICurrentUser>(),
            Localizer(),
            NullLogger<PasswordMutationService>.Instance
        );
    }

    private static IIdentityUnitOfWork CreateTxUnitOfWork()
    {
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
        return uow;
    }

    // ── AdminResetPasswordWithOtpCommandHandler (bulk TenantIds) ─────────────

    [Fact]
    public async Task AdminResetPasswordWithOtp_MalformedTenantIdInList_DoesNotCrash_FailsClosedWithInvalidId()
    {
        var otpId = Guid.NewGuid();
        var otpService = Substitute.For<IOtpService>();
        otpService
            .PeekOtpAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Identity.Domain.Enums.OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, null, OtpId: otpId));
        otpService
            .ConsumeByIdAsync(
                otpId,
                Arg.Any<string>(),
                Identity.Domain.Enums.OtpPurpose.PasswordReset,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var validTenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = validTenantId,
            Username = "someone",
            Email = "someone@example.com",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
        };

        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository
            .GetAllByEmailForPasswordResetAsync("someone@example.com", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });

        var uow = CreateTxUnitOfWork();
        var handler = new UserResetPasswordWithOtpCommandHandler(
            otpService,
            adminRepository,
            Substitute.For<IPasswordResetTokenRepository>(),
            CreateAdminResetMutationService(adminRepository, uow),
            uow,
            _realIdEncryption,
            Localizer()
        );

        var command = new UserResetPasswordWithOtpCommand(
            "someone@example.com",
            "123456",
            "NewPassword@123",
            TenantIds: ["not-a-valid-encrypted-payload!!", _realIdEncryption.Encrypt(validTenantId)]
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "malformed encrypted tenantId entries must fail closed with 422 instead of throwing 500"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        admin.PasswordHash.Should().Be("old-hash");
        await otpService
            .DidNotReceiveWithAnyArgs()
            .ConsumeByIdAsync(default, default!, default, default, default);
    }

    /// <summary>
    /// SF-4 regression: revoking refresh tokens alone doesn't touch an access token the
    /// admin's device already holds. Every admin actually reset must also be marked in
    /// IAccountRevocationCache so that token is rejected on its next request too.
    /// </summary>
    [Fact]
    public async Task AdminResetPasswordWithOtp_MarksEveryResetAdmin_InAccountRevocationCache()
    {
        var otpId = Guid.NewGuid();
        var otpService = Substitute.For<IOtpService>();
        otpService
            .PeekOtpAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Identity.Domain.Enums.OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, null, OtpId: otpId));
        otpService
            .ConsumeByIdAsync(
                otpId,
                Arg.Any<string>(),
                Identity.Domain.Enums.OtpPurpose.PasswordReset,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var adminA = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "a",
            Email = "shared@example.com",
            PasswordHash = "old",
            IsActive = true,
            IsAccountActivated = true,
        };
        var adminB = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "b",
            Email = "shared@example.com",
            PasswordHash = "old",
            IsActive = true,
            IsAccountActivated = true,
        };

        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository
            .GetAllByEmailForPasswordResetAsync("shared@example.com", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { adminA, adminB });

        var refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var auditHubSubscriptions = Substitute.For<IAuditHubSubscriptionRegistry>();
        var uow = CreateTxUnitOfWork();

        var handler = new UserResetPasswordWithOtpCommandHandler(
            otpService,
            adminRepository,
            Substitute.For<IPasswordResetTokenRepository>(),
            CreateAdminResetMutationService(
                adminRepository,
                uow,
                refreshTokenRepository,
                revocationCache,
                auditHubSubscriptions
            ),
            uow,
            _realIdEncryption,
            Localizer()
        );

        var command = new UserResetPasswordWithOtpCommand(
            "shared@example.com",
            "123456",
            "NewPassword@123",
            TenantIds: null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await refreshTokenRepository
            .Received(1)
            .RevokeAllForAdminAsync(adminA.Id, Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await refreshTokenRepository
            .Received(1)
            .RevokeAllForAdminAsync(adminB.Id, Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await revocationCache.Received(1).MarkRevokedAsync(adminA.Id);
        await revocationCache.Received(1).MarkRevokedAsync(adminB.Id);
        auditHubSubscriptions.Received(1).RequestAdminRevocation(adminA.Id);
        auditHubSubscriptions.Received(1).RequestAdminRevocation(adminB.Id);
    }

    // ── RequestMagicLinkLoginCommandHandler ──────────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task RequestMagicLinkLogin_MalformedTenantId_NotThrow_StaysEnumerationSafe(
        string badTenantId
    )
    {
        var handler = new RequestMagicLinkLoginCommandHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IEmailSender>(),
            _realIdEncryption,
            Substitute.For<ITenantUrlResolver>(),
            Substitute.For<ILogger<RequestMagicLinkLoginCommandHandler>>()
        );

        var command = new RequestMagicLinkLoginCommand("someone@example.com", badTenantId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
    }

    // ── VerifyMagicLinkLoginCommandHandler ───────────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task VerifyMagicLinkLogin_MalformedTenantId_NotThrow(string badTenantId)
    {
        var handler = new VerifyMagicLinkLoginCommandHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            _realIdEncryption,
            Localizer(),
            Substitute.For<IMapper>(),
            Substitute.For<ITwoFactorPendingTicketService>()
        );

        var command = new VerifyMagicLinkLoginCommand(
            "some-raw-token",
            badTenantId,
            "device",
            "127.0.0.1"
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a malformed tenant hint on the magic-link verification endpoint must not crash before the token is even checked"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse(); // falls through to invalid-token since no admin is mocked
    }

    // ── Verify2FACommandHandler ───────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task Verify2FA_MalformedTenantId_NotThrow(string badTenantId)
    {
        var handler = new Verify2FACommandHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new SecurityOptions { MaxFailedAttempts = 5, LockoutMinutes = 15 }
            ),
            Localizer(),
            Substitute.For<IMapper>(),
            _realIdEncryption,
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>()
        );

        var command = new Verify2FACommand("someone", "pw", "123456", badTenantId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a malformed tenant hint on the 2FA verification endpoint (still pre-full-authentication) must not crash"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse(); // falls through to invalid-credentials since no admin is mocked
    }
}
