using CatalogPricing.Application.Authorization;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Tests.Authorization;

public sealed class CatalogPricingOperationalScopeGuardTests
{
    private readonly Guid _homeTenantId = Guid.NewGuid();
    private readonly Guid _switchedTenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _siteId = Guid.NewGuid();
    private readonly Guid _departmentId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _facilityId = Guid.NewGuid();

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IDepartmentReader _departments = Substitute.For<IDepartmentReader>();

    public CatalogPricingOperationalScopeGuardTests()
    {
        _currentUser.TenantId.Returns(_homeTenantId);
        _currentUser.EffectiveTenantId.Returns(_switchedTenantId);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenNullScopeAndNotTenantWide_FailsClosedWithNotFound()
    {
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var result = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: null,
            siteId: null,
            departmentId: null
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenNullScopeAndTenantWide_SucceedsWithoutVenueReaders()
    {
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var result = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: null,
            siteId: null,
            departmentId: null
        );

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task EnsureCanAccessScope_UsesPrimaryBranchAccess_WhenBranchProvidedWithoutVenue()
    {
        _scope
            .CanAccessBranchAsync(_switchedTenantId, _branchId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var allowed = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: _branchId,
            siteId: null,
            departmentId: null
        );
        var denied = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: Guid.NewGuid(),
            siteId: null,
            departmentId: null
        );

        Assert.True(allowed.IsSuccess);
        Assert.True(denied.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, denied.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenHomeTenantPassedInsteadOfEffectiveTenant_FailsClosed()
    {
        _scope
            .HasTenantWideScopeAsync(_homeTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var result = await guard.EnsureCanAccessScopeAsync(
            _homeTenantId,
            branchId: _branchId,
            siteId: null,
            departmentId: null
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessScope_DepartmentResolvesParentBranchAndRejectsBranchMismatch()
    {
        _departments
            .GetByIdAsync(_switchedTenantId, _departmentId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    _departmentId,
                    _switchedTenantId,
                    "Coaching",
                    _branchId,
                    true,
                    null,
                    "Coaching",
                    "المدربين"
                )
            );
        _scope
            .CanAccessBranchAsync(_switchedTenantId, _branchId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(
            _currentUser,
            _scope,
            departments: _departments
        );

        var allowed = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: null,
            siteId: null,
            departmentId: _departmentId
        );
        var mismatched = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: Guid.NewGuid(),
            siteId: null,
            departmentId: _departmentId
        );

        Assert.True(allowed.IsSuccess);
        Assert.True(mismatched.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, mismatched.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessAsync_WhenVenueProfileReaderAbsent_FailsClosedEvenIfCallerHasGrants()
    {
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope, profiles: null);

        var result = await guard.EnsureCanAccessAsync(_switchedTenantId, _profileId, _resourceId);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessAsync_AlignsTargetResourceIdToSchedulableResourceIdWhenProvided()
    {
        _profiles
            .GetByIdAsync(_switchedTenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    _profileId,
                    _switchedTenantId,
                    "Padel Court",
                    true,
                    true,
                    1,
                    _facilityId,
                    _siteId
                )
            );
        _scope
            .CanAccessAsync(
                _switchedTenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == _siteId
                    && t.FacilityId == _facilityId
                    && t.ResourceId == _resourceId
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope, _profiles);

        var withResource = await guard.EnsureCanAccessAsync(
            _switchedTenantId,
            _profileId,
            _resourceId
        );
        var withoutResource = await guard.EnsureCanAccessAsync(
            _switchedTenantId,
            _profileId,
            schedulableResourceId: null
        );

        Assert.True(withResource.IsSuccess);
        Assert.True(withoutResource.IsFailure);
        await _scope
            .Received(1)
            .CanAccessAsync(
                _switchedTenantId,
                Arg.Is<OperationalScopeTarget>(t => t.ResourceId == _profileId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ResolveAccessibleScopeAsync_ReturnsBatchAllowedBranchesSitesDepartmentsAndAlignedProfiles()
    {
        var blockedBranchId = Guid.NewGuid();
        var allowedSiteId = Guid.NewGuid();
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(false);
        _departments
            .GetByIdsAsync(
                _switchedTenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, DepartmentSummary>
                {
                    [_departmentId] = new DepartmentSummary(
                        _departmentId,
                        _switchedTenantId,
                        "Ops",
                        _branchId,
                        true,
                        null,
                        "Ops",
                        "العمليات"
                    ),
                }
            );
        _scope
            .GetAccessibleBranchIdsAsync(
                _switchedTenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns([_branchId]);
        _scope
            .GetAccessibleSiteIdsAsync(
                _switchedTenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([allowedSiteId]);
        _profiles
            .GetOperationalScopeTargetsAsync(
                _switchedTenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([new FacilityResourceProfileScopeTarget(_profileId, _facilityId, _siteId)]);
        _scope
            .GetAccessibleResourceIdsAsync(
                _switchedTenantId,
                Arg.Is<IReadOnlyCollection<OperationalScopeTarget>>(targets =>
                    targets.Any(t => t.ResourceId == _resourceId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns([_resourceId]);

        var guard = new CatalogPricingOperationalScopeGuard(
            _currentUser,
            _scope,
            _profiles,
            _departments
        );

        var filter = await guard.ResolveAccessibleScopeAsync(
            _switchedTenantId,
            [_branchId, blockedBranchId],
            [_departmentId],
            [allowedSiteId, Guid.NewGuid()],
            [(_profileId, _resourceId)]
        );

        Assert.False(filter.IsTenantWide);
        Assert.Contains(_branchId, filter.AllowedBranchIds);
        Assert.DoesNotContain(blockedBranchId, filter.AllowedBranchIds);
        Assert.Contains(_departmentId, filter.AllowedDepartmentIds);
        Assert.Contains(allowedSiteId, filter.AllowedSiteIds);
        Assert.Contains(_profileId, filter.AllowedProfileIds);
        Assert.Contains(_resourceId, filter.AllowedResourceIds);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenBranchAllowedButProfileForbidden_FailsClosed()
    {
        _scope
            .CanAccessBranchAsync(_switchedTenantId, _branchId, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(false);
        _profiles
            .GetByIdAsync(_switchedTenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    _profileId,
                    _switchedTenantId,
                    "Other Branch Court",
                    true,
                    true,
                    1,
                    _facilityId,
                    _siteId
                )
            );
        _scope
            .CanAccessAsync(
                _switchedTenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope, _profiles);

        var result = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: _branchId,
            siteId: null,
            departmentId: null,
            facilityResourceProfileId: _profileId,
            schedulableResourceId: _resourceId
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenBranchAllowedButSiteForbidden_FailsClosed()
    {
        var forbiddenSiteId = Guid.NewGuid();
        _scope
            .CanAccessBranchAsync(_switchedTenantId, _branchId, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        _scope
            .HasTenantWideScopeAsync(_switchedTenantId, ct: Arg.Any<CancellationToken>())
            .Returns(false);
        _scope
            .GetAccessibleSiteIdsAsync(
                _switchedTenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var result = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: _branchId,
            siteId: forbiddenSiteId,
            departmentId: null
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task EnsureCanAccessScope_WhenOrphanSchedulableResourceWithoutProfile_FailsClosed()
    {
        _scope
            .CanAccessBranchAsync(_switchedTenantId, _branchId, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var guard = new CatalogPricingOperationalScopeGuard(_currentUser, _scope);

        var result = await guard.EnsureCanAccessScopeAsync(
            _switchedTenantId,
            branchId: _branchId,
            siteId: null,
            departmentId: null,
            facilityResourceProfileId: null,
            schedulableResourceId: _resourceId
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, result.Error.Code);
    }
}
