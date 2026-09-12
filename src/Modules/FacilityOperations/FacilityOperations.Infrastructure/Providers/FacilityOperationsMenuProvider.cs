using Core.Application.Abstractions.Seeding;

namespace FacilityOperations.Infrastructure.Providers;

/// <summary>
/// FacilityOperations module menu provider.
///
/// Contributes to the single shared "venue" workspace (Key: "venue") alongside
/// ResourceSchedulingBookingMenuProvider — FacilityOperations + ResourceSchedulingBooking are
/// one commercial product, "SCRIPE Venue" (AGENTS.md §19), gated by the single
/// "Venue.Enabled" pack feature (Entitlements' SportsOperationsPacksFeatureProvider), not by
/// two separate per-module flags.
/// </summary>
public sealed class FacilityOperationsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "FacilityOperations";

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
        new List<MenuItemDefinition>
        {
            new(
                Slug: "venue-setup",
                NameEn: "Venue & Site Setup",
                NameAr: "إعداد المنشأة والموقع",
                Route: "/venue/venue-setup",
                Icon: "Building2",
                SortOrder: 1,
                Resource: "venue-profiles"
            ),
            new(
                Slug: "facility-registry",
                NameEn: "Facility Registry",
                NameAr: "سجل المرافق",
                Route: "/venue/facilities",
                Icon: "List",
                SortOrder: 2,
                Resource: "facilities"
            ),
            new(
                Slug: "resource-profiles",
                NameEn: "Resource Profiles",
                NameAr: "ملفات الموارد",
                Route: "/venue/resource-profiles",
                Icon: "Building2",
                SortOrder: 3,
                Resource: "facility-resource-profiles"
            ),
        }.AsReadOnly();
}
