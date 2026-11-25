using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class ResetAdminPasswordCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ILogger<ResetAdminPasswordCommandHandler> _logger = Substitute.For<
        ILogger<ResetAdminPasswordCommandHandler>
    >();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly ResetAdminPasswordCommandHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-admin-id";

    public ResetAdminPasswordCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _idEncryption.TryDecrypt(EncryptedId).Returns(_adminId);
        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true));
        var mutationService = new PasswordMutationService(
            _passwordHasher,
            _passwordValidator,
            policyService,
            Substitute.For<IPasswordHistoryRepository>(),
            _adminRepository,
            Substitute.For<IUserRepository>(),
            _refreshTokenRepository,
            _unitOfWork,
            _revocationCache,
            _auditHubSubscriptions,
            _auditService,
            _emailSender,
            Substitute.For<ICurrentUser>(),
            _localizer,
            NullLogger<PasswordMutationService>.Instance
        );
        _handler = new ResetAdminPasswordCommandHandler(
            _adminRepository,
            _idEncryption,
            mutationService,
            _unitOfWork,
            _dataScopeService,
            _localizer
        );
    }

    /// <summary>
    /// Regression test for SF-6: an admin force-resetting another admin's password (the
    /// admins.reset_password-gated remediation action) is the strongest possible compromise
    /// signal, yet did NEITHER of the two things every other password-reset/change path does —
    /// it never revoked existing refresh tokens NOR marked the account in the revocation cache.
    /// Both the refresh token and any already-issued access token must die immediately, mirroring
    /// AdminResetPasswordWithOtpCommandHandler / ChangeAdminPasswordCommandHandler.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRevokeAllSessions_AndMarkAccountRevoked_OnSuccessfulReset()
    {
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = tenantId,
            Username = "someadmin",
            Email = "someadmin@example.test",
            PasswordHash = "old-hash",
            IsAccountActivated = true,
            FailedLoginAttempts = 3,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
        };
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantId]));
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");

        var result = await _handler.Handle(
            new ResetAdminPasswordCommand(EncryptedId, "NewPassword@123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        admin.PasswordHash.Should().Be("new-hash");
        admin.MustChangePassword.Should().BeTrue();
        admin.FailedLoginAttempts.Should().Be(0);
        admin.LockoutEnd.Should().BeNull();

        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForAdminAsync(_adminId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _revocationCache.Received(1).MarkRevokedAsync(_adminId);
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
        await _dataScopeService
            .Received(1)
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldDenySharedAccountOutsideCompletePermissionScopeBeforeSideEffects()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = tenantA,
            Username = "shared-admin",
            Email = "shared@example.test",
            PasswordHash = "old-hash",
            AdminRoles = [new AdminRole { TenantId = tenantB }],
        };
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantA]));
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(
            new ResetAdminPasswordCommand(EncryptedId, "NewPassword@123"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _refreshTokenRepository
            .DidNotReceive()
            .RevokeAllForAdminAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _passwordValidator
            .DidNotReceive()
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRevokeAuditSubscriptions_WhenCutoffCacheFailsAfterPasswordResetIsSaved()
    {
        var admin = new Admin
        {
            Id = _adminId,
            Username = "admin",
            Email = "admin@example.com",
            PasswordHash = "old-hash",
            IsAccountActivated = true,
            FailedLoginAttempts = 3,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
        };
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");
        _revocationCache
            .MarkRevokedAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DateTimeOffset>(new InvalidOperationException("Cache unavailable")));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(
                new ResetAdminPasswordCommand(EncryptedId, "NewPassword@123"),
                CancellationToken.None
            )
        );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
    }

    [Fact]
    public async Task Handle_ShouldNotRevokeSessions_WhenPasswordPolicyFails()
    {
        var admin = new Admin
        {
            Id = _adminId,
            Username = "someadmin",
            Email = "someadmin@example.test",
            PasswordHash = "old-hash",
        };
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Error.Validation("password.tooWeak", "too weak")));

        var result = await _handler.Handle(
            new ResetAdminPasswordCommand(EncryptedId, "weak"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForAdminAsync(default, default, default);
        await _revocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default);
    }

    [Fact]
    public async Task Handle_ShouldForwardPrincipalAndTenantIdentifiersToPasswordValidationContext()
    {
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = tenantId,
            Username = "nileadmin",
            Email = "nileadmin@nileclub.test",
            FirstName = "Omar",
            LastName = "Hassan",
            PasswordHash = "old-hash",
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Nile Sporting Club",
                Code = "nileclub",
            },
        };
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _passwordHasher.Hash("StrongReset#99").Returns("new-hash");

        var result = await _handler.Handle(
            new ResetAdminPasswordCommand(EncryptedId, "StrongReset#99"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _passwordValidator
            .Received(1)
            .ValidateAsync(
                "StrongReset#99",
                tenantId,
                Arg.Is<PasswordValidationContext?>(ctx =>
                    ctx != null
                    && ctx.TenantId == tenantId
                    && ctx.Username == "nileadmin"
                    && ctx.Email == "nileadmin@nileclub.test"
                    && ctx.FirstName == "Omar"
                    && ctx.LastName == "Hassan"
                    && ctx.TenantName == "Nile Sporting Club"
                    && ctx.TenantCode == "nileclub"
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
