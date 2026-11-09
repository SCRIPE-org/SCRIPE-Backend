using AstraFlow.Mapper;
using AwesomeAssertions;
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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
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
        var handler = new AdminLoginCommandHandler(
            Substitute.For<IAdminRepository>(),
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
            Substitute.For<ILogger<AdminLoginCommandHandler>>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IAccountSetupService>()
        );

        var command = new AdminLoginCommand("someone", "pw", badTenantId, "device", "127.0.0.1");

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
        var handler = new AdminRequestPasswordResetCommandHandler(
            Substitute.For<IOtpService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IAdminRepository>(),
            _realIdEncryption,
            Substitute.For<IConfiguration>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ILogger<AdminRequestPasswordResetCommandHandler>>()
        );

        var command = new AdminRequestPasswordResetCommand("someone@example.com", badTenantId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeTrue("anti-enumeration: this endpoint always reports success");
        result.Value.Sent.Should().BeTrue();
    }

    // ── AdminResetPasswordWithOtpCommandHandler (bulk TenantIds) ─────────────

    [Fact]
    public async Task AdminResetPasswordWithOtp_OneMalformedTenantIdAmongValid_DoesNotCrash_OtherStillProcessed()
    {
        var otpService = Substitute.For<IOtpService>();
        otpService
            .VerifyOtpAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Identity.Domain.Enums.OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, null));

        var validTenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = validTenantId,
            Username = "someone",
            Email = "someone@example.com",
            PasswordHash = "old-hash",
        };

        var adminRepository = Substitute.For<IAdminRepository>();
        adminRepository
            .GetAllByEmailForPasswordResetAsync("someone@example.com", Arg.Any<CancellationToken>())
            .Returns(new List<Admin> { admin });

        var handler = new AdminResetPasswordWithOtpCommandHandler(
            otpService,
            adminRepository,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IIdentityUnitOfWork>(),
            _realIdEncryption,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ILogger<AdminResetPasswordWithOtpCommandHandler>>(),
            Localizer()
        );

        var command = new AdminResetPasswordWithOtpCommand(
            "someone@example.com",
            "123456",
            "NewPassword@123",
            TenantIds: ["not-a-valid-encrypted-payload!!", _realIdEncryption.Encrypt(validTenantId)]
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "one malformed entry in the bulk TenantIds list must not crash the whole password-reset request"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result
            .IsSuccess.Should()
            .BeTrue("the valid tenant id in the same list must still be processed");
    }

    /// <summary>
    /// SF-4 regression: revoking refresh tokens alone doesn't touch an access token the
    /// admin's device already holds. Every admin actually reset must also be marked in
    /// IAccountRevocationCache so that token is rejected on its next request too.
    /// </summary>
    [Fact]
    public async Task AdminResetPasswordWithOtp_MarksEveryResetAdmin_InAccountRevocationCache()
    {
        var otpService = Substitute.For<IOtpService>();
        otpService
            .VerifyOtpAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Identity.Domain.Enums.OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true, null));

        var adminA = new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "a",
            Email = "shared@example.com",
            PasswordHash = "old",
        };
        var adminB = new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Username = "b",
            Email = "shared@example.com",
            PasswordHash = "old",
        };

        var adminRepository = Substitute.For<IAdminRepository>();
        adminRepository
            .GetAllByEmailForPasswordResetAsync("shared@example.com", Arg.Any<CancellationToken>())
            .Returns(new List<Admin> { adminA, adminB });

        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var auditHubSubscriptions = Substitute.For<IAuditHubSubscriptionRegistry>();

        var handler = new AdminResetPasswordWithOtpCommandHandler(
            otpService,
            adminRepository,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IIdentityUnitOfWork>(),
            _realIdEncryption,
            Substitute.For<IRefreshTokenRepository>(),
            revocationCache,
            auditHubSubscriptions,
            Substitute.For<IEmailSender>(),
            Substitute.For<ILogger<AdminResetPasswordWithOtpCommandHandler>>(),
            Localizer()
        );

        var command = new AdminResetPasswordWithOtpCommand(
            "shared@example.com",
            "123456",
            "NewPassword@123",
            TenantIds: null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        revocationCache.Received(1).MarkRevokedAsync(adminA.Id);
        revocationCache.Received(1).MarkRevokedAsync(adminB.Id);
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
            Substitute.For<IAdminRepository>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<IIdentityUnitOfWork>(),
            _realIdEncryption,
            Substitute.For<ITenantUrlResolver>(),
            Substitute.For<ILogger<RequestMagicLinkLoginCommandHandler>>()
        );

        var command = new RequestMagicLinkLoginCommand("someone@example.com", badTenantId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result
            .IsSuccess.Should()
            .BeTrue("anti-enumeration: this endpoint always reports Sent = true");
        result.Value.Sent.Should().BeTrue();
    }

    // ── VerifyMagicLinkLoginCommandHandler ───────────────────────────────────

    [Theory]
    [MemberData(nameof(BadTenantIds))]
    public async Task VerifyMagicLinkLogin_MalformedTenantId_NotThrow(string badTenantId)
    {
        var handler = new VerifyMagicLinkLoginCommandHandler(
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            _realIdEncryption,
            Localizer(),
            Substitute.For<IMapper>()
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
            Substitute.For<IAdminRepository>(),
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
            Substitute.For<ISubscriptionStatusProvider>()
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
