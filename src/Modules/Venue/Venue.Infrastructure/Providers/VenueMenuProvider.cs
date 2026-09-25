using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>
/// Sovereign Venue module menu provider.
/// Emits a structured, 5-group hierarchical menu tree for the "venue" workspace.
/// </summary>
public sealed class VenueMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Venue";

    public WorkspaceDefinition Workspace => new(
        Key: "venue",
        NameEn: "Venue",
        NameAr: "المنشآت والملاعب",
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
            // ── 1. Root Operational Dashboard ──
            new(
                Slug: "venue-dashboard",
                NameEn: "Dashboard",
                NameAr: "لوحة التحكم",
                Route: "/venue",
                Icon: "LayoutDashboard",
                SortOrder: 10,
                Resource: "venue-dashboard"
            ),

            // ── 2. Schedule & Bookings Group ──
            new(
                Slug: "venue-group-schedule",
                NameEn: "Schedule & Bookings",
                NameAr: "الجدول والحجوزات",
                Icon: "Calendar",
                Route: null,
                SortOrder: 20,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-calendar",
                        NameEn: "Calendar Grid",
                        NameAr: "تقويم العمليات",
                        Route: "/venue/calendar",
                        Icon: "CalendarDays",
                        SortOrder: 1,
                        Resource: "reservations"
                    ),
                    new(
                        Slug: "venue-new-booking",
                        NameEn: "New Booking",
                        NameAr: "حجز جديد",
                        Route: "/venue/bookings/new",
                        Icon: "CalendarPlus",
                        SortOrder: 2,
                        Resource: "reservations"
                    ),
                    new(
                        Slug: "venue-attention",
                        NameEn: "Attention Queue",
                        NameAr: "مركز الانتباه",
                        Route: "/venue/attention",
                        Icon: "AlertTriangle",
                        SortOrder: 3,
                        Resource: "venue-attention"
                    )
                }
            ),

            // ── 3. Facilities & Assets Group ──
            new(
                Slug: "venue-group-facilities",
                NameEn: "Facilities & Assets",
                NameAr: "المنشآت والملاعب",
                Icon: "Building2",
                Route: null,
                SortOrder: 30,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-facilities",
                        NameEn: "Facilities & Courts",
                        NameAr: "سجل المنشآت والملاعب",
                        Route: "/venue/facilities",
                        Icon: "Building2",
                        SortOrder: 1,
                        Resource: "facilities"
                    ),
                    new(
                        Slug: "venue-resource-builder",
                        NameEn: "Resource Builder",
                        NameAr: "منشئ الموارد",
                        Route: "/venue/resource-builder",
                        Icon: "Boxes",
                        SortOrder: 2,
                        Resource: "schedulable-resources"
                    ),
                    new(
                        Slug: "venue-availability",
                        NameEn: "Operating Hours",
                        NameAr: "ساعات العمل والإتاحة",
                        Route: "/venue/availability",
                        Icon: "Clock",
                        SortOrder: 3,
                        Resource: "availability-calendars"
                    )
                }
            ),

            // ── 4. Commercial & Money Group ──
            new(
                Slug: "venue-group-commercial",
                NameEn: "Commercial & Rates",
                NameAr: "المالية والتسعير",
                Icon: "DollarSign",
                Route: null,
                SortOrder: 40,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-pricing",
                        NameEn: "Pricing Rules",
                        NameAr: "قواعد التسعير",
                        Route: "/venue/pricing",
                        Icon: "Tag",
                        SortOrder: 1,
                        Resource: "venue-dashboard"
                    ),
                    new(
                        Slug: "venue-receivables",
                        NameEn: "Invoices & Receivables",
                        NameAr: "الفواتير والمستحقات",
                        Route: "/venue/money/receivables",
                        Icon: "Receipt",
                        SortOrder: 2,
                        Resource: "venue-dashboard"
                    ),
                    new(
                        Slug: "venue-payments",
                        NameEn: "Payment History",
                        NameAr: "سجل المدفوعات",
                        Route: "/venue/money/payments",
                        Icon: "CreditCard",
                        SortOrder: 3,
                        Resource: "venue-dashboard"
                    )
                }
            ),

            // ── 5. Setup & Profile Group ──
            new(
                Slug: "venue-group-settings",
                NameEn: "Settings & Setup",
                NameAr: "الإعدادات والتكوين",
                Icon: "Settings",
                Route: null,
                SortOrder: 50,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-setup",
                        NameEn: "Venue & Site Profile",
                        NameAr: "إعداد المنشأة والموقع",
                        Route: "/venue/venue-setup",
                        Icon: "Sliders",
                        SortOrder: 1,
                        Resource: "venue-profiles"
                    )
                }
            )
        }.AsReadOnly();
}
