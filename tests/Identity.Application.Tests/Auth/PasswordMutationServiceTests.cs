using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.Admin;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Unit tests for <see cref="PasswordMutationService"/> validating impersonation blocks,
/// current/history reuse rejection, history backfill + retention pruning (<c>0..24</c>),
/// atomic <c>CommitUnitOfWork: false</c> separation, and post-commit security side effects.
/// </summary>
public sealed class PasswordMutationServiceTests
{
    private readonly PasswordHasher _hasher = new();
    private readonly ITenantPasswordValidator _validator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly ISecurityPolicyService _policyService =
        Substitute.For<ISecurityPolicyService>();
    private readonly IPasswordHistoryRepository _historyRepo =
        Substitute.For<IPasswordHistoryRepository>();
    private readonly IAdminRepository _adminRepo = Substitute.For<IAdminRepository>();
    private readonly ICustomerAccountRepository _userRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHub =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly IEmailSender _scopedEmailSender = Substitute.For<IEmailSender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly PasswordMutationService _sut;

    public PasswordMutationServiceTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        _validator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _emailSender.ForRole(EmailSenderRole.Auth).Returns(_scopedEmailSender);
        _revocationCache
            .MarkRevokedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(DateTimeOffset.UtcNow);

        _sut = new PasswordMutationService(
            _hasher,
            _validator,
            _policyService,
            _historyRepo,
            _adminRepo,
            _userRepo,
            _refreshRepo,
            _unitOfWork,
            _revocationCache,
            _auditHub,
            _auditService,
            _emailSender,
            _currentUser,
            _localizer,
            NullLogger<PasswordMutationService>.Instance
        );
    }

    [Fact]
    public async Task MutateAdminPasswordAsync_ShouldRejectImpersonationUnlessExplicitlyAllowed()
    {
        var tenantId = Guid.NewGuid();
        var admin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "adm1",
            Email = "adm1@club.test",
            PasswordHash = _hasher.Hash("Old!Pass123"),
        };

        _currentUser.IsImpersonating.Returns(true);
        _policyService
            .GetPasswordPolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, true, true, true, null, 0, true));

        var blocked = await _sut.MutateAdminPasswordAsync(
            admin,
            "BrandNew!Pass123",
            new PasswordMutationOptions(PasswordMutationKind.SelfChange)
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);

        var allowed = await _sut.MutateAdminPasswordAsync(
            admin,
            "BrandNew!Pass123",
            new PasswordMutationOptions(
                PasswordMutationKind.AdminReset,
                AllowDuringImpersonation: true,
                SendNotificationEmail: false
            )
        );
        allowed.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task MutateAdminPasswordAsync_ShouldRejectCurrentAndHistoryReuseThenBackfillAndPrune()
    {
        var tenantId = Guid.NewGuid();
        var currentHash = _hasher.Hash("Current!Pass9");
        var historyHash = _hasher.Hash("Older!Pass8");
        var admin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "adm2",
            FirstName = "Ali",
            Email = "ali@club.test",
            PasswordHash = currentHash,
            MustChangePassword = true,
            FailedLoginAttempts = 5,
            LockoutEnd = DateTime.UtcNow.AddMinutes(15),
        };

        _policyService
            .GetPasswordPolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    10,
                    128,
                    true,
                    true,
                    true,
                    true,
                    null,
                    HistoryCount: 3,
                    CheckBreachedPasswords: true
                )
            );
        _historyRepo
            .GetRecentHashesAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                3,
                Arg.Any<CancellationToken>()
            )
            .Returns([historyHash]);

        var sameAsCurrent = await _sut.MutateAdminPasswordAsync(
            admin,
            "Current!Pass9",
            new PasswordMutationOptions(PasswordMutationKind.SelfChange)
        );
        sameAsCurrent.IsFailure.Should().BeTrue();
        sameAsCurrent.Error.Code.Should().Be(ErrorCodes.PasswordHistoryReuse);

        var historyReuse = await _sut.MutateAdminPasswordAsync(
            admin,
            "Older!Pass8",
            new PasswordMutationOptions(PasswordMutationKind.SelfChange)
        );
        historyReuse.IsFailure.Should().BeTrue();
        historyReuse.Error.Code.Should().Be(ErrorCodes.PasswordHistoryReuse);

        // When no history rows exist yet for count > 1, both previousHash and newHash are recorded and excess pruned
        _historyRepo
            .GetRecentHashesAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                3,
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        _historyRepo
            .GetRecentHashesAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                1,
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        // Wrong current password must fail before hashing/mutating anything
        var wrongCurrent = await _sut.MutateAdminPasswordAsync(
            admin,
            "FreshVault!Pass10",
            new PasswordMutationOptions(
                PasswordMutationKind.SelfChange,
                RequireCurrentPassword: true,
                CurrentPassword: "Wrong!Current1"
            )
        );
        wrongCurrent.IsFailure.Should().BeTrue();
        wrongCurrent.Error.Code.Should().Be(ErrorCodes.PasswordIncorrect);

        var rotated = await _sut.MutateAdminPasswordAsync(
            admin,
            "FreshVault!Pass10",
            new PasswordMutationOptions(
                PasswordMutationKind.SelfChange,
                RequireCurrentPassword: true,
                CurrentPassword: "Current!Pass9"
            )
        );

        rotated.IsSuccess.Should().BeTrue();
        rotated.Value.RevocationCutoffUtc.Should().NotBeNull();
        admin.PasswordLastChanged.Should().NotBeNull();
        admin.MustChangePassword.Should().BeFalse();
        admin.FailedLoginAttempts.Should().Be(0);
        admin.LockoutEnd.Should().BeNull();
        _hasher.Verify("FreshVault!Pass10", admin.PasswordHash).Should().BeTrue();

        await _historyRepo
            .Received(2)
            .AddAsync(Arg.Any<PasswordHistory>(), Arg.Any<CancellationToken>());
        await _historyRepo
            .Received(1)
            .PruneExcessAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                1,
                Arg.Any<CancellationToken>()
            );
        await _refreshRepo
            .Received(1)
            .RevokeAllForAdminAsync(admin.Id, Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHub.Received(1).RequestAdminRevocation(admin.Id);
        await _revocationCache.Received(1).MarkRevokedAsync(admin.Id, Arg.Any<CancellationToken>());
        await _auditService
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.PasswordChanged,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _scopedEmailSender
            .Received(1)
            .SendTemplatedEmailAsync(
                "ali@club.test",
                "PasswordChanged",
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task MutateCustomerAccountPasswordAsync_ShouldDeferSideEffectsWhenCommitIsFalseAndSkipHistoryWhenZero()
    {
        var tenantId = Guid.NewGuid();
        var user = new CustomerAccountEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "athlete1",
            FirstName = "Nour",
            Email = "nour@club.test",
            PasswordHash = _hasher.Hash("Old!UserPass7"),
            MustChangePassword = true,
            FailedLoginAttempts = 4,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
        };

        _policyService
            .GetPasswordPolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    8,
                    128,
                    true,
                    true,
                    true,
                    true,
                    null,
                    HistoryCount: 0,
                    CheckBreachedPasswords: true
                )
            );

        var staged = await _sut.MutateCustomerAccountPasswordAsync(
            user,
            "NewAthlete!Pass99",
            new PasswordMutationOptions(
                PasswordMutationKind.PasswordResetOtp,
                CommitUnitOfWork: false
            )
        );

        staged.IsSuccess.Should().BeTrue();
        staged.Value.RevocationCutoffUtc.Should().BeNull();
        user.PasswordLastChanged.Should().NotBeNull();
        user.MustChangePassword.Should().BeFalse();
        user.FailedLoginAttempts.Should().Be(0);
        user.LockoutEnd.Should().BeNull();

        _userRepo.Received(1).MarkPasswordCredentialsUpdated(user);
        await _historyRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
        await _auditService
            .DidNotReceiveWithAnyArgs()
            .LogSecurityEventAsync(default!, default!, default);

        // Post-commit publication triggers revocation, audit, and notification without admin SignalR hub call
        var cutoff = await _sut.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.CustomerAccount,
            user.Id,
            user.Email,
            user.FirstName!,
            user.Username,
            PasswordMutationKind.PasswordResetMagicLink
        );

        cutoff.Should().NotBeNull();
        _auditHub.DidNotReceiveWithAnyArgs().RequestAdminRevocation(default);
        await _revocationCache.Received(1).MarkRevokedAsync(user.Id, Arg.Any<CancellationToken>());
        await _auditService
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.PasswordReset,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _scopedEmailSender
            .Received(1)
            .SendTemplatedEmailAsync(
                "nour@club.test",
                "PasswordChanged",
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<CancellationToken>()
            );

        // RecordInitialPasswordHistoryAsync skips when HistoryCount is 0 and records when positive
        await _sut.RecordInitialPasswordHistoryAsync(
            PasswordPrincipalType.CustomerAccount,
            user.Id,
            user.PasswordHash,
            tenantId
        );
        await _historyRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var retainedTenantId = Guid.NewGuid();
        _policyService
            .GetPasswordPolicyAsync(retainedTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    8,
                    128,
                    true,
                    true,
                    true,
                    true,
                    null,
                    HistoryCount: 3,
                    CheckBreachedPasswords: true
                )
            );
        await _sut.RecordInitialPasswordHistoryAsync(
            PasswordPrincipalType.CustomerAccount,
            user.Id,
            user.PasswordHash,
            retainedTenantId
        );
        await _historyRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PasswordHistory>(h =>
                    h.PrincipalType == PasswordPrincipalType.CustomerAccount
                    && h.PrincipalId == user.Id
                    && h.PasswordHash == user.PasswordHash
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
