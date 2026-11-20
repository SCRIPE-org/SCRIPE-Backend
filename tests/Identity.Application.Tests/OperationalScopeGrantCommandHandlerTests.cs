using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityContext;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>Security contract for direct command dispatch, independent of controller attributes.</summary>
public sealed class OperationalScopeGrantCommandHandlerTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _managerId = Guid.NewGuid();
    private readonly Guid _recipientId = Guid.NewGuid();
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly IOperationalScopeGrantRepository _grants =
        Substitute.For<IOperationalScopeGrantRepository>();
    private readonly IAdminRepository _admins = Substitute.For<IAdminRepository>();
    private readonly ITenantMembershipRepository _memberships =
        Substitute.For<ITenantMembershipRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public OperationalScopeGrantCommandHandlerTests()
    {
        _currentUser.Id.Returns(_managerId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _ids.TryDecrypt("admin-id").Returns(_recipientId);
        _ids.TryDecrypt("target-id").Returns(_targetId);
        _admins
            .GetByIdAsync(_recipientId, Arg.Any<CancellationToken>())
            .Returns(new Admin { Id = _recipientId, TenantId = _tenantId });
        _l[Arg.Any<string>()].Returns("invalid");
    }

    [Fact]
    public async Task Grant_RejectsDirectDispatchWithoutScopeManagementPermission()
    {
        var result = await GrantHandler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _grants.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Grant_PersistsAnAuditableTrimmedReasonWhenAuthorized()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _ids.Encrypt(Arg.Any<Guid>()).Returns("grant-id");

        var result = await GrantHandler()
            .Handle(Command(reason: "  temporary venue cover  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("grant-id");
        await _grants
            .Received(1)
            .AddAsync(
                Arg.Is<OperationalScopeGrant>(grant =>
                    grant.TenantId == _tenantId
                    && grant.AdminId == _recipientId
                    && grant.TargetKind == OperationalScopeTargetKind.Facility
                    && grant.TargetId == _targetId
                    && grant.Reason == "temporary venue cover"
                    && grant.GrantedByAdminId == _managerId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Grant_RejectsAnOverlongReasonBeforeWriting()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);

        var result = await GrantHandler()
            .Handle(Command(reason: new string('x', 501)), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _grants.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Grant_TenantContextRequiresReasonExpiryAndProtectedPlatformRecipient()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _ids.TryDecrypt("tenant-target").Returns(_tenantId);
        _admins
            .GetByIdIgnoreFiltersAsync(_recipientId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = _recipientId,
                    IsActive = true,
                    IsProtected = true,
                    IsSuperAdmin = true,
                    TenantId = null,
                }
            );
        _ids.Encrypt(Arg.Any<Guid>()).Returns("grant-id");

        var command = new GrantOperationalScopeCommand(
            "admin-id",
            OperationalScopeTargetKind.TenantContext,
            "tenant-target",
            "incident review",
            DateTime.UtcNow.AddHours(1)
        );
        var result = await GrantHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _grants
            .Received(1)
            .AddAsync(
                Arg.Is<OperationalScopeGrant>(grant =>
                    grant.AdminId == _recipientId
                    && grant.TenantId == _tenantId
                    && grant.TargetKind == OperationalScopeTargetKind.TenantContext
                    && grant.TargetId == _tenantId
                    && grant.Reason == "incident review"
                    && grant.ExpiresAt.HasValue
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("reason required", false)]
    public async Task Grant_TenantContextRejectsMissingReasonOrExpiry(
        string? reason,
        bool includeExpiry
    )
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _ids.TryDecrypt("tenant-target").Returns(_tenantId);
        _admins
            .GetByIdIgnoreFiltersAsync(_recipientId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = _recipientId,
                    IsActive = true,
                    IsProtected = true,
                    IsSuperAdmin = true,
                    TenantId = null,
                }
            );

        var command = new GrantOperationalScopeCommand(
            "admin-id",
            OperationalScopeTargetKind.TenantContext,
            "tenant-target",
            reason,
            includeExpiry ? DateTime.UtcNow.AddHours(1) : null
        );
        var result = await GrantHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _grants.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Revoke_RejectsDirectDispatchWithoutScopeManagementPermission()
    {
        _ids.TryDecrypt("grant-id").Returns(Guid.NewGuid());
        var handler = new RevokeOperationalScopeCommandHandler(
            _grants,
            _unitOfWork,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(
            new RevokeOperationalScopeCommand("grant-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _grants.DidNotReceive().Update(Arg.Any<OperationalScopeGrant>());
    }

    private GrantOperationalScopeCommandHandler GrantHandler() =>
        new(_grants, _admins, _memberships, _unitOfWork, _currentUser, _ids, _l);

    private static GrantOperationalScopeCommand Command(string? reason = null) =>
        new("admin-id", OperationalScopeTargetKind.Facility, "target-id", reason, null);
}
