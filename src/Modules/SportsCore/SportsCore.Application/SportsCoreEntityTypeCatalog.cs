using Core.Application.Abstractions;

namespace SportsCore.Application;

/// <summary>
/// Declares the canonical entity-type keys owned by the SportsCore Shared Kernel.
/// </summary>
public sealed class SportsCoreEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "sports-core.sport",
            "SportsCore",
            "Sport",
            "الرياضة",
            "sports-core.sports",
            hasFrontendScreen: false
        );

        registry.Register(
            "sports-core.discipline",
            "SportsCore",
            "Sport Discipline",
            "التخصص الرياضي",
            "sports-core.sports",
            hasFrontendScreen: false
        );
    }
}
