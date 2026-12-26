using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>
/// Sovereign Venue module menu provider.
/// Emits a structured, 5-group hierarchical menu tree for the "venue" workspace,
/// aligned with the 7 core operator pillars.
/// </summary>
public sealed class VenueMenuProvider : IModuleMenuProvider
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public WorkspaceDefinition Workspace =>
        new(
            Key: "venue",
            NameEn: "Venue",
            NameAr: "المرافق والحجوزات",
            Icon: "MapPin",
            SortOrder: 30,
            ColorHue: 342,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Venue.Enabled",
            HomeRoute: "/venue"
        );

    /// <inheritdoc />
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ── 1. Operations Group ──
            new(
                Slug: "venue-group-operations",
                NameEn: "Operations",
                NameAr: "العمليات والحجوزات",
                Icon: "LayoutDashboard",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        "venue-dashboard",
                        "Overview",
                        "لوحة العمليات",
                        "/venue",
                        "LayoutDashboard",
                        1,
                        Resource: "venue-dashboard"
                    ),
                    new(
                        "venue-calendar",
                        "Calendar",
                        "تقويم العمليات",
                        "/venue/calendar",
                        "CalendarDays",
                        2,
                        Resource: "reservations"
                    ),
                    new(
                        "venue-booking-create",
                        "New Booking",
                        "حجز جديد",
                        "/venue/bookings/new",
                        "CalendarPlus",
                        3,
                        Resource: "reservations.create"
                    ),
                    new(
                        "venue-customers",
                        "Customers",
                        "العملاء والضيوف",
                        "/venue/customers",
                        "Users",
                        4,
                        Resource: "contacts"
                    ),
                    new(
                        "venue-attention",
                        "Attention Queue",
                        "مركز الانتباه",
                        "/venue/attention",
                        "AlertTriangle",
                        5,
                        Resource: "venue-attention"
                    ),
                }
            ),
            // ── 2. Resources & Locations Group ──
            new(
                Slug: "venue-group-spaces",
                NameEn: "Spaces & Locations",
                NameAr: "المساحات والمواقع",
                Icon: "Building2",
                Route: null,
                SortOrder: 20,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        "venue-resources",
                        "Resources & Spaces",
                        "الموارد والمساحات",
                        "/venue/resources",
                        "Layers",
                        1,
                        Resource: "schedulable-resources"
                    ),
                    new(
                        "venue-facilities",
                        "Branches & Facilities",
                        "الفروع والمجمعات",
                        "/venue/facilities",
                        "Building",
                        2,
                        Resource: "facilities"
                    ),
                }
            ),
            // ── 3. Commercial & Money Group ──
            new(
                Slug: "venue-group-commercial",
                NameEn: "Money & Rates",
                NameAr: "المالية والتسعير",
                Icon: "Receipt",
                Route: null,
                SortOrder: 30,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        "venue-money",
                        "Financial Overview",
                        "النظرة المالية العامة",
                        "/venue/money",
                        "WalletCards",
                        1,
                        Resource: "finance.receivables",
                        FeatureFlag: "Finance.Enabled"
                    ),
                    new(
                        "venue-receivables",
                        "Invoices & Receivables",
                        "الفواتير والمستحقات",
                        "/venue/money/receivables",
                        "Receipt",
                        2,
                        Resource: "finance.receivables",
                        FeatureFlag: "Finance.Enabled"
                    ),
                    new(
                        "venue-payments",
                        "Payment History",
                        "سجل المدفوعات",
                        "/venue/money/payments",
                        "CreditCard",
                        3,
                        Resource: "finance.payments",
                        FeatureFlag: "Finance.Enabled"
                    ),
                    new(
                        "venue-pricing",
                        "Pricing & Rates",
                        "قواعد التسعير والتعريفات",
                        "/venue/pricing",
                        "Tag",
                        4,
                        Resource: "catalog-pricing.view-commercials",
                        FeatureFlag: "CatalogPricing.Enabled"
                    ),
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
                    new(
                        "venue-reports",
                        "Reports & Analytics",
                        "التقارير والتحليلات",
                        "/venue/reports",
                        "BarChart3",
                        1,
                        Resource: "venue-reports"
                    ),
                }
            ),
            // ── 5. Settings Group ──
            new(
                Slug: "venue-group-settings",
                NameEn: "Settings",
                NameAr: "الإعدادات والتكوين",
                Icon: "Settings",
                Route: null,
                SortOrder: 50,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        "venue-settings",
                        "Venue Settings",
                        "إعدادات المنشأة",
                        "/venue/settings",
                        "Settings",
                        1,
                        Resource: "facilities"
                    ),
                }
            ),
        }.AsReadOnly();
}
