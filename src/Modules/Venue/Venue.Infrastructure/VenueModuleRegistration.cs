using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure;

/// <summary>
/// Registers the sovereign Venue module routes and metadata with the platform module registry.
/// </summary>
internal sealed class VenueModuleRegistration : IModuleRegistration
{
    /// <summary>
    /// Registers the Venue module identifier, base API route prefix, and version.
    /// </summary>
    /// <param name="registry">The platform module registry.</param>
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Venue", "/api/v1/venue-profiles", "1.0");
    }
}
