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
            // ── 1. Operations & Bookings Group ──
            new(
                Slug: "venue-group-operations",
                NameEn: "Operations & Bookings",
                NameAr: "العمليات والحجوزات",
                Icon: "LayoutDashboard",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-dashboard",
                        NameEn: "Operations Dashboard",
                        NameAr: "لوحة التحكم",
                        Route: "/venue",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "venue-dashboard"
                    ),
                    new(
                        Slug: "venue-calendar",
                        NameEn: "Calendar Grid",
                        NameAr: "تقويم العمليات",
                        Route: "/venue/calendar",
                        Icon: "CalendarDays",
                        SortOrder: 2,
                        Resource: "reservations"
                    ),
                    new(
                        Slug: "venue-new-booking",
                        NameEn: "New Booking",
                        NameAr: "حجز جديد",
                        Route: "/venue/bookings/new",
                        Icon: "CalendarPlus",
                        SortOrder: 3,
                        Resource: "reservations"
                    ),
                    new(
                        Slug: "venue-attention",
                        NameEn: "Attention Queue",
                        NameAr: "مركز الانتباه",
                        Route: "/venue/attention",
                        Icon: "AlertTriangle",
                        SortOrder: 4,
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
                    ),
                    new(
                        Slug: "venue-resource-profiles",
                        NameEn: "Resource Profiles",
                        NameAr: "ملفات تعريف الموارد",
                        Route: "/venue/resource-profiles",
                        Icon: "Layers",
                        SortOrder: 4,
                        Resource: "facility-resource-profiles"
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
                        Resource: "catalog-pricing.view-commercials"
                    ),
                    new(
                        Slug: "venue-receivables",
                        NameEn: "Invoices & Receivables",
                        NameAr: "الفواتير والمستحقات",
                        Route: "/venue/money/receivables",
                        Icon: "Receipt",
                        SortOrder: 2,
                        Resource: "finance.receivables"
                    ),
                    new(
                        Slug: "venue-payments",
                        NameEn: "Payment History",
                        NameAr: "سجل المدفوعات",
                        Route: "/venue/money/payments",
                        Icon: "CreditCard",
                        SortOrder: 3,
                        Resource: "finance.payments"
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
                    ),
                    new(
                        Slug: "venue-sites",
                        NameEn: "Sites & Campuses",
                        NameAr: "المواقع والمجمعات",
                        Route: "/venue/sites",
                        Icon: "MapPin",
                        SortOrder: 2,
                        Resource: "sites"
                    )
                }
            )
        }.AsReadOnly();
}
