using Core.Application.Abstractions.Seeding;

namespace CatalogPricing.Infrastructure.Providers;

/// <summary>
/// CatalogPricing module menu provider.
///
/// Contributes to the single shared "venue" workspace (Key: "venue") alongside
/// <c>FacilityOperationsMenuProvider</c> and <c>ResourceSchedulingBookingMenuProvider</c> — matches
/// their shipped Slice A/B precedent exactly (the generator's own default template declares an
/// isolated "catalog-pricing" workspace, which would fragment a single operator's venue surface
/// across two primary-rail entries; corrected here to the established convention). The
/// <c>WorkspaceSeeder</c> smart-syncs (upserts) by <c>Workspace.Key</c>, so multiple providers
/// declaring the identical "venue" definition is safe and expected.
///
/// This work package builds no controllers or pages yet (Domain + Infrastructure only — see the
/// work-package report), so <see cref="GetMenuItems"/> is empty. A later Application/frontend work
/// package adds catalog/pricing screens under <c>/venue/...</c> here.
/// </summary>
public sealed class CatalogPricingMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CatalogPricing";

    public WorkspaceDefinition Workspace => new(
        Key: "venue",
        NameEn: "Venue",
        NameAr: "المنشآت",
        Icon: "LayoutGrid",
        SortOrder: 30,
        ColorHue: 342,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly,
        FeatureFlag: "Venue.Enabled",
        HomeRoute: "/venue"
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>().AsReadOnly();
}
