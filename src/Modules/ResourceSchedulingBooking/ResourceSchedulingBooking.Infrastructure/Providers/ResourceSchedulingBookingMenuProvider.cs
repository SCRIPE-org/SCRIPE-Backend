using Core.Application.Abstractions.Seeding;

namespace ResourceSchedulingBooking.Infrastructure.Providers;

/// <summary>
/// ResourceSchedulingBooking module menu provider.
///
/// Contributes to the single shared "venue" workspace (Key: "venue") alongside
/// FacilityOperationsMenuProvider — see that provider's doc comment for the rationale.
/// </summary>
public sealed class ResourceSchedulingBookingMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "ResourceSchedulingBooking";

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
                Slug: "resource-builder",
                NameEn: "Resource Builder",
                NameAr: "منشئ الموارد",
                Route: "/venue/resource-builder",
                Icon: "Boxes",
                SortOrder: 3,
                Resource: "schedulable-resources"
            ),
        }.AsReadOnly();
}
