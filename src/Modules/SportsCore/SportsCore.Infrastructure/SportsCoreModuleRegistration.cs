using Core.Infrastructure.Architecture;

namespace SportsCore.Infrastructure;

/// <summary>
/// Registers the SportsCore Shared Kernel routes and metadata with the platform module registry.
/// </summary>
internal sealed class SportsCoreModuleRegistration : IModuleRegistration
{
    /// <inheritdoc />
    public void Register(ModuleRegistry registry)
    {
        registry.Register("SportsCore", "/api/v1/sports", "1.0");
    }
}
