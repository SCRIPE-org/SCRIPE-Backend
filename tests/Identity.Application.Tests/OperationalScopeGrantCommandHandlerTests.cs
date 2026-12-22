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
    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly ITenantMembershipRepository _memberships =
        Substitute.For<ITenantMembershipRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly IOperationalScopeTargetOwnershipVerifier _verifier =
        Substitute.For<IOperationalScopeTargetOwnershipVerifier>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public OperationalScopeGrantCommandHandlerTests()
    {
        _currentUser.Id.Returns(_managerId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _ids.TryDecrypt("admin-id").Returns(_recipientId);
        _ids.TryDecrypt("target-id").Returns(_targetId);
        _admins
            .GetByIdAsync(_recipientId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _recipientId, TenantId = _tenantId });
        _verifier
            .VerifyAsync(_tenantId, Arg.Any<string>(), _targetId, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeTargetOwnershipResult(
                    true,
                    new OperationalScopeTarget(Guid.NewGuid(), _targetId, Guid.NewGuid())
                )
            );
        _scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _scopeResolver
            .GetAccessibleFacilityIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([_targetId]);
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
                new global::Identity.Domain.Entities.User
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
                new global::Identity.Domain.Entities.User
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

    [Fact]
    public async Task Grant_FailsClosed_WhenTargetVerifiersOrScopeResolverOrCoordinatesAreMissing()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var noVerifiersHandler = new GrantOperationalScopeCommandHandler(
            _grants,
            _admins,
            _memberships,
            _unitOfWork,
            _currentUser,
            _ids,
            _l,
            targetVerifiers: [],
            scopeAccessResolver: _scopeResolver
        );
        var noVerifierRes = await noVerifiersHandler.Handle(
            Command("no verifier"),
            CancellationToken.None
        );
        noVerifierRes.IsFailure.Should().BeTrue();
        noVerifierRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var noResolverHandler = new GrantOperationalScopeCommandHandler(
            _grants,
            _admins,
            _memberships,
            _unitOfWork,
            _currentUser,
            _ids,
            _l,
            targetVerifiers: [_verifier],
            scopeAccessResolver: null
        );
        var noResolverRes = await noResolverHandler.Handle(
            Command("no resolver"),
            CancellationToken.None
        );
        noResolverRes.IsFailure.Should().BeTrue();
        noResolverRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var nullCoordVerifier = Substitute.For<IOperationalScopeTargetOwnershipVerifier>();
        nullCoordVerifier
            .VerifyAsync(_tenantId, "Site", _targetId, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));
        var nullCoordsHandler = new GrantOperationalScopeCommandHandler(
            _grants,
            _admins,
            _memberships,
            _unitOfWork,
            _currentUser,
            _ids,
            _l,
            targetVerifiers: [nullCoordVerifier],
            scopeAccessResolver: _scopeResolver
        );
        var nullCoordsRes = await nullCoordsHandler.Handle(
            new GrantOperationalScopeCommand(
                "admin-id",
                OperationalScopeTargetKind.Site,
                "target-id",
                "no coords",
                null
            ),
            CancellationToken.None
        );
        nullCoordsRes.IsFailure.Should().BeTrue();
        nullCoordsRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GrantAndRevoke_TenantContextAndForeignBranch_DeniedForBranchRestrictedOperator()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _ids.TryDecrypt("tenant-target").Returns(_tenantId);
        _scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var grantCtxRes = await GrantHandler()
            .Handle(
                new GrantOperationalScopeCommand(
                    "admin-id",
                    OperationalScopeTargetKind.TenantContext,
                    "tenant-target",
                    "escalation",
                    DateTime.UtcNow.AddHours(1)
                ),
                CancellationToken.None
            );
        grantCtxRes.IsFailure.Should().BeTrue();
        grantCtxRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var grantIdCtx = Guid.NewGuid();
        var grantIdBranch = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();
        _ids.TryDecrypt("g-ctx").Returns(grantIdCtx);
        _ids.TryDecrypt("g-branch").Returns(grantIdBranch);
        _grants
            .GetByIdAsync(grantIdCtx, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeGrant
                {
                    Id = grantIdCtx,
                    TenantId = _tenantId,
                    TargetKind = OperationalScopeTargetKind.TenantContext,
                    TargetId = _tenantId,
                }
            );
        _grants
            .GetByIdAsync(grantIdBranch, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeGrant
                {
                    Id = grantIdBranch,
                    TenantId = _tenantId,
                    TargetKind = OperationalScopeTargetKind.Branch,
                    TargetId = otherBranchId,
                }
            );
        var branchVerifier = Substitute.For<IOperationalScopeTargetOwnershipVerifier>();
        branchVerifier
            .VerifyAsync(_tenantId, "Branch", otherBranchId, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null));
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                otherBranchId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var revokeHandler = new RevokeOperationalScopeCommandHandler(
            _grants,
            _unitOfWork,
            _currentUser,
            _ids,
            _l,
            targetVerifiers: [branchVerifier],
            scopeAccessResolver: _scopeResolver
        );

        var revokeCtxRes = await revokeHandler.Handle(
            new RevokeOperationalScopeCommand("g-ctx"),
            CancellationToken.None
        );
        revokeCtxRes.IsFailure.Should().BeTrue();
        revokeCtxRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var revokeBranchRes = await revokeHandler.Handle(
            new RevokeOperationalScopeCommand("g-branch"),
            CancellationToken.None
        );
        revokeBranchRes.IsFailure.Should().BeTrue();
        revokeBranchRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _grants.DidNotReceive().Update(Arg.Any<OperationalScopeGrant>());
    }

    [Fact]
    public async Task Grant_RejectsSelfGrant_WhenCallerUsesPersonalAccessTokenEvenIfSuperAdmin()
    {
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsPersonalAccessToken.Returns(true);
        _ids.TryDecrypt("admin-id").Returns(_managerId);
        _admins
            .GetByIdAsync(_managerId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _managerId, TenantId = _tenantId });

        var result = await GrantHandler()
            .Handle(Command("pat self-grant attempt"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _grants
            .DidNotReceive()
            .AddAsync(Arg.Any<OperationalScopeGrant>(), Arg.Any<CancellationToken>());
    }

    private GrantOperationalScopeCommandHandler GrantHandler() =>
        new(
            _grants,
            _admins,
            _memberships,
            _unitOfWork,
            _currentUser,
            _ids,
            _l,
            targetVerifiers: [_verifier],
            scopeAccessResolver: _scopeResolver
        );

    private static GrantOperationalScopeCommand Command(string? reason = null) =>
        new("admin-id", OperationalScopeTargetKind.Facility, "target-id", reason, null);
}
