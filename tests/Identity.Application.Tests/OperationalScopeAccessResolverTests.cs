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
    private readonly IAdminRepository _admins = Substitute.For<IAdminRepository>();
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
        _admins
            .GetProtectedAdminAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns((Admin?)null);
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
            .Returns(new Admin { Id = _adminId });

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeTrue();
    }

    [Fact]
    public async Task Restricted_OverrideAllowsAndWritesAnAuditRecord()
    {
        SetMode(VenueOperatorScopeMode.Restricted);
        _currentUser.HasPermission("venue.scope.override").Returns(true);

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
    public async Task ForeignTenantIsDeniedBeforePolicyAndGrantResolution()
    {
        _currentUser.CanAccessTenant(_tenantId).Returns(false);

        var allowed = await _sut.CanAccessAsync(_tenantId, Target(), CancellationToken.None);

        allowed.Should().BeFalse();
        await _tenants.DidNotReceiveWithAnyArgs().GetByIdWithSettingsAsync(default, default);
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
