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
                SortOrder: 4,
                Resource: "schedulable-resources"
            ),
            new(
                Slug: "availability",
                NameEn: "Availability",
                NameAr: "الإتاحة",
                Route: "/venue/availability",
                Icon: "Clock",
                SortOrder: 5,
                Resource: "availability-calendars"
            ),
            new(
                Slug: "new-booking",
                NameEn: "New Booking",
                NameAr: "حجز جديد",
                Route: "/venue/bookings/new",
                Icon: "CalendarPlus",
                SortOrder: 6,
                Resource: "reservations"
            ),
            new(
                Slug: "operations-calendar",
                NameEn: "Operations Calendar",
                NameAr: "تقويم العمليات",
                Route: "/venue/calendar",
                Icon: "CalendarDays",
                SortOrder: 7,
                Resource: "reservations"
            ),
            new(
                Slug: "attention-center",
                NameEn: "Attention Center",
                NameAr: "مركز الانتباه",
                Route: "/venue/attention",
                Icon: "ShieldAlert",
                SortOrder: 8,
                Resource: "venue-attention"
            ),
        }.AsReadOnly();
}
