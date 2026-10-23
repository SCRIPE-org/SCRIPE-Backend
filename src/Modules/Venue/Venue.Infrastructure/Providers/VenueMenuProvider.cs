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
                    new("venue-dashboard", "Operations Dashboard", "لوحة التحكم", "/venue", "LayoutDashboard", 1, Resource: "venue-dashboard"),
                    new("venue-calendar", "Calendar Grid", "تقويم العمليات", "/venue/calendar", "CalendarDays", 2, Resource: "reservations"),
                    new("venue-booking-create", "New Booking", "حجز جديد", "/venue/bookings/new", "CalendarPlus", 3, Resource: "reservations"),
                    new("venue-attention", "Attention Queue", "مركز الانتباه", "/venue/attention", "AlertTriangle", 4, Resource: "venue-attention"),
                    new("venue-customers", "Customers & Guests", "العملاء والضيوف", "/venue/customers", "Users", 5, Resource: "parties"),
                }
            ),

            // ── 2. Courts & Facilities Group ──
            new(
                Slug: "venue-group-spaces",
                NameEn: "Courts & Facilities",
                NameAr: "المنشآت والملاعب",
                Icon: "Building2",
                Route: null,
                SortOrder: 20,
                Children: new List<MenuItemDefinition>
                {
                    new("venue-resources", "Courts & Spaces", "الملاعب والمساحات", "/venue/resources", "Layers", 1, Resource: "schedulable-resources"),
                    new("venue-facilities", "Facilities & Complexes", "المجمعات والمنشآت", "/venue/facilities", "Building", 2, Resource: "facilities"),
                    new("venue-availability", "Operating Hours & Schedules", "ساعات العمل والإتاحة", "/venue/availability", "Clock", 3, Resource: "availability-calendars"),
                    new("venue-resource-profiles", "Resource Profiles", "ملفات تعريف الموارد", "/venue/resource-profiles", "FileSliders", 4, Resource: "facility-resource-profiles"),
                    new("venue-resource-builder", "Resource Builder", "منشئ الموارد", "/venue/resource-builder", "Boxes", 5, Resource: "schedulable-resources"),
                }
            ),

            // ── 3. Commercial & Rates Group ──
            new(
                Slug: "venue-group-commercial",
                NameEn: "Commercial & Rates",
                NameAr: "المالية والتسعير",
                Icon: "Receipt",
                Route: null,
                SortOrder: 30,
                Children: new List<MenuItemDefinition>
                {
                    new("venue-money", "Financial Overview", "النظرة المالية العامة", "/venue/money", "WalletCards", 1, Resource: "finance.receivables"),
                    new("venue-receivables", "Invoices & Receivables", "الفواتير والمستحقات", "/venue/money/receivables", "Receipt", 2, Resource: "finance.receivables"),
                    new("venue-payments", "Payment History", "سجل المدفوعات", "/venue/money/payments", "CreditCard", 3, Resource: "finance.payments"),
                    new("venue-pricing", "Pricing & Rates", "قواعد التسعير والتعريفات", "/venue/pricing", "Tag", 4, Resource: "catalog-pricing.view-commercials"),
                }
            ),

            // ── 4. Analytics & Reports Group ──
            new(
                Slug: "venue-group-analytics",
                NameEn: "Analytics & Reports",
                NameAr: "التقارير والتحليلات",
                Icon: "BarChart3",
                Route: null,
                SortOrder: 40,
                Children: new List<MenuItemDefinition>
                {
                    new("venue-reports", "Reports & Analytics", "التقارير والتحليلات", "/venue/reports", "BarChart3", 1, Resource: "venue-reports"),
                }
            ),

            // ── 5. Settings & Setup Group ──
            new(
                Slug: "venue-group-settings",
                NameEn: "Settings & Setup",
                NameAr: "الإعدادات والتكوين",
                Icon: "Settings",
                Route: null,
                SortOrder: 50,
                Children: new List<MenuItemDefinition>
                {
                    new("venue-setup", "Venue & Site Profile", "إعداد المنشأة والموقع", "/venue/venue-setup", "Sliders", 1, Resource: "venue-profiles"),
                    new("venue-sites", "Sites & Campuses", "المواقع والمجمعات", "/venue/sites", "MapPin", 2, Resource: "sites"),
                    new("venue-settings", "Venue Settings", "إعدادات المنشأة", "/venue/settings", "Settings", 3, Resource: "facilities"),
                }
            )
        }.AsReadOnly();
}
