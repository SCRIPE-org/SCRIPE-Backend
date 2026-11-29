using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>
/// Sovereign permission provider for the unified Venue module.
/// All permissions strictly require <c>RequiredModule = "Venue"</c>, guaranteeing seamless
/// permission synchronization when a tenant subscribes to an edition enabling <c>Venue.Enabled</c>.
/// </summary>
public sealed partial class VenuePermissionProvider : IModulePermissionProvider
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        [
            .. GetFacilityPermissions(),
            .. GetResourceAndAvailabilityPermissions(),
            .. GetBookingLifecyclePermissions(),
            .. GetOperationalAndRequestPermissions(),
        ];
}
