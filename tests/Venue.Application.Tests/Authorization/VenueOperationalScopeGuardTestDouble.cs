using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Authorization;

/// <summary>
/// Explicit test-only scope decision. Legacy tests use Allow; denial tests use Deny and must
/// assert that protected work stops before availability or lifecycle side effects execute.
/// </summary>
internal static class VenueOperationalScopeGuardTestDouble
{
    public static VenueOperationalScopeGuard Allow() => new TestGuard(true);

    public static VenueOperationalScopeGuard Deny() => new TestGuard(false);

    private sealed class TestGuard : VenueOperationalScopeGuard
    {
        private readonly bool _allow;

        public TestGuard(bool allow)
            : base(
                Substitute.For<ICurrentUser>(),
                Substitute.For<IFacilityResourceProfileReader>(),
                Substitute.For<IOperationalScopeAccessResolver>(),
                Substitute.For<ILocalizer>()
            )
        {
            _allow = allow;
        }

        public override Task<Result> EnsureCanAccessAsync(
            SchedulableResource resource,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                _allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found")
            );

        public override Task<Result> EnsureCanAccessFacilityProfileAsync(
            Guid tenantId,
            Guid facilityResourceProfileId,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                _allow ? Result.Success() : Error.NotFound(ErrorCodes.NotFound, "Not found")
            );

        public override Task<IReadOnlyList<SchedulableResource>> FilterAccessibleResourcesAsync(
            IReadOnlyCollection<SchedulableResource> resources,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyList<SchedulableResource>>(
                _allow ? resources.ToList() : Array.Empty<SchedulableResource>()
            );
    }
}
