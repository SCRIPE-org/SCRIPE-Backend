using Core.Application.Abstractions.Seeding;

namespace SportsCore.Infrastructure.Providers;

/// <summary>
/// Feature definition provider for the SportsCore Shared Kernel.
/// Defaults to enabled (<c>"true"</c>) across editions, independent of <c>Academy.Enabled</c>.
/// </summary>
public sealed class SportsCoreFeatureProvider : IModuleFeatureProvider
{
    /// <inheritdoc />
    public string ModuleName => "SportsCore";

    /// <inheritdoc />
    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "SportsCore.Enabled",
                "Sports Taxonomy Core",
                "النواة الأساسية للرياضات",
                "Shared kernel enabling canonical sports and disciplines taxonomy across SCRIPE modules.",
                "النواة المشتركة لتفعيل تصنيف الرياضات والتخصصات القياسية عبر وحدات المنصة.",
                "Boolean",
                "true",
                "Sports Core",
                10
            ),
        ];
}
