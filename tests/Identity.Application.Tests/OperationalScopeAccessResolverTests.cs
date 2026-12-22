using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Security contract for Venue operational data scope. These tests exercise Identity's policy
/// decision independently from Facility/RSB, which own the hierarchy facts and protected data.
/// </summary>
public sealed class OperationalScopeAccessResolverTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly IOperationalScopeGrantRepository _grants =
        Substitute.For<IOperationalScopeGrantRepository>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly OperationalScopeAccessResolver _sut;

    public OperationalScopeAccessResolverTests()
    {
        _currentUser.Id.Returns(_adminId);
        _currentUser.IsAdmin.Returns(true);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.HasPermission("venue.scope.override").Returns(false);
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(false);
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<OperationalScopeGrant>());
        _sut = new OperationalScopeAccessResolver(_currentUser, _tenants, _admins, _grants, _audit);
    }

    [Fact]
    public async Task TenantWide_DefaultAllowsAnAuthorizedTenantOperator()
    {
        SetMode(VenueOperatorScopeMode.TenantWide);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeTrue();
        await _grants
            .DidNotReceiveWithAnyArgs()
            .GetActiveForAdminAndTenantAsync(default, default, default);
    }

    [Fact]
    public async Task Restricted_DeniesByDefaultWhenNoGrantMatches()
    {
        SetMode(VenueOperatorScopeMode.Restricted);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeFalse();
    }

    [Theory]
    [InlineData(OperationalScopeTargetKind.Site)]
    [InlineData(OperationalScopeTargetKind.Facility)]
    [InlineData(OperationalScopeTargetKind.Resource)]
    public async Task Restricted_AllowsEachExplicitScopeLevelAndItsOwnedDescendants(
        OperationalScopeTargetKind kind
    )
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        var target = Target();
        var targetId = kind switch
        {
            OperationalScopeTargetKind.Site => target.SiteId,
            OperationalScopeTargetKind.Facility => target.FacilityId,
            OperationalScopeTargetKind.Resource => target.ResourceId,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([new OperationalScopeGrant { TargetKind = kind, TargetId = targetId }]);

        var allowed = await _sut.CanAccessAsync(_tenantId, target, CancellationToken.None);

        allowed.Should().BeTrue();
    }

    [Fact]
    public async Task Restricted_DoesNotTreatAResourceGrantAsFacilityAuthority()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        var target = Target();
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new OperationalScopeGrant
                {
                    TargetKind = OperationalScopeTargetKind.Resource,
                    TargetId = Guid.NewGuid(),
                },
            ]);

        var allowed = await _sut.CanAccessAsync(_tenantId, target, CancellationToken.None);

        allowed.Should().BeFalse();
    }

    [Fact]
    public async Task Restricted_ProtectedTenantOwnerRetainsTenantWideAuthority()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _adminId });

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeTrue();
    }

    [Fact]
    public async Task Restricted_OverrideAllowsAndWritesAnAuditRecord()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(true);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeTrue();
        await _audit
            .Received(1)
            .WriteLogAsync(
                Arg.Is<AuditLog>(log =>
                    log.EventType == "VenueOperationalScopeOverrideUsed" && log.UserId == _adminId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Restricted_CrossTenantOverridePermission_AndPatOrMembershipOwnerShortcuts_AreDenied()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        _currentUser.HasPermission("venue.scope.override").Returns(true);
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(false);

        (await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None)).Should().BeFalse();

        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = _adminId });

        _currentUser.IsPersonalAccessToken.Returns(true);
        (await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None)).Should().BeFalse();

        _currentUser.IsPersonalAccessToken.Returns(false);
        _currentUser.IsMembershipContext.Returns(true);
        (await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task InactiveOrSuspendedTenant_IsDeniedBeforeGrantResolution()
    {
        _tenants
            .GetByIdWithSettingsAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = _tenantId,
                    Name = "Suspended",
                    Code = "susp",
                    IsActive = true,
                    IsSuspended = true,
                    Settings = new TenantSettings
                    {
                        TenantId = _tenantId,
                        VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
                    },
                }
            );

        (await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None)).Should().BeFalse();

        _tenants
            .GetByIdWithSettingsAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = _tenantId,
                    Name = "Inactive",
                    Code = "inact",
                    IsActive = false,
                    Settings = new TenantSettings
                    {
                        TenantId = _tenantId,
                        VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
                    },
                }
            );

        (await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task ForeignTenantIsDeniedBeforePolicyAndGrantResolution()
    {
        _currentUser.CanAccessTenant(_tenantId).Returns(false);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeFalse();
        await _tenants.DidNotReceiveWithAnyArgs().GetByIdWithSettingsAsync(default, default);
    }

    [Fact]
    public async Task SuperAdminPersonalAccessToken_WithoutTenantAccess_IsDeniedBeforePolicyResolution()
    {
        SetMode(VenueOperatorScopeMode.TenantWide);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.IsPersonalAccessToken.Returns(true);
        _currentUser.CanAccessTenant(_tenantId).Returns(false);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeFalse();
        await _tenants.DidNotReceiveWithAnyArgs().GetByIdWithSettingsAsync(default, default);
    }

    [Fact]
    public async Task EmptyTenantId_IsDeniedFailClosed_EvenForProtectedSuperAdmin()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);

        var allowed = await _sut.CanAccessAsync(Guid.Empty, Target(), CancellationToken.None);

        allowed.Should().BeFalse();
        await _tenants.DidNotReceiveWithAnyArgs().GetByIdWithSettingsAsync(default, default);
    }

    [Fact]
    public async Task GetAccessibleResourceIds_WhenRestrictedOverride_WritesPerResourceAuditRecords()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        _currentUser.HasPermissionForTenant("venue.scope.override", _tenantId).Returns(true);
        var target1 = Target();
        var target2 = Target();

        var allowed = await _sut.GetAccessibleResourceIdsAsync(
            _tenantId,
            [target1, target2],
            CancellationToken.None
        );

        allowed.Should().BeEquivalentTo([target1.ResourceId, target2.ResourceId]);
        await _audit
            .Received(1)
            .WriteLogsAsync(
                Arg.Is<IEnumerable<AuditLog>>(logs =>
                    logs.Count() == 2
                    && logs.Any(l =>
                        l.EventType == "VenueOperationalScopeOverrideUsed"
                        && l.EntityType == "OperationalScopeTarget"
                        && l.EntityId == target1.ResourceId.ToString()
                        && l.UserId == _adminId
                    )
                    && logs.Any(l =>
                        l.EventType == "VenueOperationalScopeOverrideUsed"
                        && l.EntityType == "OperationalScopeTarget"
                        && l.EntityId == target2.ResourceId.ToString()
                        && l.UserId == _adminId
                    )
                ),
                Arg.Any<CancellationToken>()
            );
        await _audit.DidNotReceiveWithAnyArgs().WriteLogAsync(default!, default);
    }

    [Fact]
    public async Task GetAccessibleResourceIds_WhenGrantBased_WritesZeroOverrideAuditRecords()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        var allowedTarget = Target();
        var deniedTarget = Target();
        _grants
            .GetActiveForAdminAndTenantAsync(_adminId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new List<OperationalScopeGrant>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        AdminId = _adminId,
                        TargetKind = OperationalScopeTargetKind.Site,
                        TargetId = allowedTarget.SiteId,
                        GrantedAt = DateTime.UtcNow.AddMinutes(-5),
                    },
                }
            );

        var allowed = await _sut.GetAccessibleResourceIdsAsync(
            _tenantId,
            [allowedTarget, deniedTarget],
            CancellationToken.None
        );

        allowed.Should().BeEquivalentTo([allowedTarget.ResourceId]);
        await _audit.DidNotReceiveWithAnyArgs().WriteLogAsync(default!, default);
        await _audit.DidNotReceiveWithAnyArgs().WriteLogsAsync(default!, default);
    }

    private void SetMode(VenueOperatorScopeMode mode) =>
        _tenants
            .GetByIdWithSettingsAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = _tenantId,
                    Name = "Venue tenant",
                    Code = "venue",
                    Settings = new TenantSettings
                    {
                        TenantId = _tenantId,
                        VenueOperatorScopeMode = mode,
                    },
                }
            );

    private static OperationalScopeTarget Target() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
}
