using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FacilityOperations.Application.Authorization;
using FacilityOperations.Domain.Entities;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Tests.Authorization;

/// <summary>
/// Explicit test-only allow policy for legacy handler tests. Authorization denial cases must
/// configure their own guard so they exercise the real failure path rather than this fixture.
/// </summary>
internal static class FacilityOperationalScopeGuardTestDouble
{
    public static FacilityOperationalScopeGuard Allow() => new TestGuard(true);

    public static FacilityOperationalScopeGuard Deny() => new TestGuard(false);

    private sealed class TestGuard : FacilityOperationalScopeGuard
    {
        private readonly bool _allow;

        public TestGuard(bool allow)
            : base(
            Substitute.For<ICurrentUser>(),
            Substitute.For<IVenueProfileRepository>(),
            Substitute.For<IFacilityRepository>(),
            Substitute.For<IOperationalScopeAccessResolver>(),
            Substitute.For<ILocalizer>())
        {
            _allow = allow;
        }

        public override Task<Result> EnsureCanAccessSiteAsync(Guid tenantId, Guid siteId, CancellationToken ct = default) =>
            Task.FromResult(_allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found"));

        public override Task<Result> EnsureCanAccessAsync(VenueProfile venue, CancellationToken ct = default) =>
            Task.FromResult(_allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found"));

        public override Task<Result> EnsureCanAccessAsync(Facility facility, CancellationToken ct = default) =>
            Task.FromResult(_allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found"));

        public override Task<Result> EnsureCanAccessAsync(FacilityResourceProfile profile, CancellationToken ct = default) =>
            Task.FromResult(_allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found"));
    }
}
