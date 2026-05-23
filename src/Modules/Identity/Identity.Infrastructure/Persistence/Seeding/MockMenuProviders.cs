using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

// ═══════════════════════════════════════════════════════════════════════════════
// Mock Module Menu Providers
// Temporary providers used to populate the App Launcher with realistic workspace
// data for testing pinning/locking UX. Will be removed once real module providers
// are deployed. Each provider has a proper parent→child hierarchy.
// ═══════════════════════════════════════════════════════════════════════════════

public sealed class MockCrmMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CRM";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "mock-crm",
            NameEn: "CRM",
            NameAr: "إدارة العملاء",
            Icon: "Users",
            SortOrder: 10,
            ColorHue: 280,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            FeatureFlag: "Modules.CRM",
            ContextScope: WorkspaceContextScope.TenantOnly,
            HomeRoute: "/crm"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "crm-dashboard",
                NameEn: "Dashboard",
                NameAr: "الرئيسية",
                Route: "/crm",
                Icon: "LayoutDashboard",
                SortOrder: 1
            ),
            new(
                Slug: "crm-sales",
                NameEn: "Sales",
                NameAr: "المبيعات",
                Icon: "TrendingUp",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "crm-leads",
                        NameEn: "Leads",
                        NameAr: "العملاء المحتملين",
                        Route: "/crm/leads",
                        Icon: "Target",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "crm-deals",
                        NameEn: "Deals",
                        NameAr: "الصفقات",
                        Route: "/crm/deals",
                        Icon: "Handshake",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "crm-pipeline",
                        NameEn: "Pipeline",
                        NameAr: "خط المبيعات",
                        Route: "/crm/pipeline",
                        Icon: "Kanban",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "crm-contacts",
                NameEn: "Contacts",
                NameAr: "جهات الاتصال",
                Icon: "Contact",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "crm-customers",
                        NameEn: "Customers",
                        NameAr: "العملاء",
                        Route: "/crm/customers",
                        Icon: "Users",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "crm-companies",
                        NameEn: "Companies",
                        NameAr: "الشركات",
                        Route: "/crm/companies",
                        Icon: "Building2",
                        SortOrder: 2
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "crm-reports",
                NameEn: "Reports",
                NameAr: "التقارير",
                Route: "/crm/reports",
                Icon: "BarChart3",
                SortOrder: 4
            ),
        }.AsReadOnly();
}

public sealed class MockHrmsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "HRMS";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "mock-hrms",
            NameEn: "HRMS",
            NameAr: "الموارد البشرية",
            Icon: "Briefcase",
            SortOrder: 11,
            ColorHue: 160,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            FeatureFlag: "Modules.HRMS",
            ContextScope: WorkspaceContextScope.TenantOnly,
            HomeRoute: "/hrms"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "hrms-dashboard",
                NameEn: "Dashboard",
                NameAr: "الرئيسية",
                Route: "/hrms",
                Icon: "LayoutDashboard",
                SortOrder: 1
            ),
            new(
                Slug: "hrms-workforce",
                NameEn: "Workforce",
                NameAr: "القوى العاملة",
                Icon: "Users",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "hrms-employees",
                        NameEn: "Employees",
                        NameAr: "الموظفين",
                        Route: "/hrms/employees",
                        Icon: "UserCheck",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "hrms-departments",
                        NameEn: "Departments",
                        NameAr: "الأقسام",
                        Route: "/hrms/departments",
                        Icon: "Network",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "hrms-positions",
                        NameEn: "Positions",
                        NameAr: "المناصب",
                        Route: "/hrms/positions",
                        Icon: "Layers",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "hrms-attendance",
                NameEn: "Attendance",
                NameAr: "الحضور",
                Icon: "Clock",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "hrms-time-tracking",
                        NameEn: "Time Tracking",
                        NameAr: "تتبع الوقت",
                        Route: "/hrms/time",
                        Icon: "Timer",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "hrms-leaves",
                        NameEn: "Leave Requests",
                        NameAr: "طلبات الإجازة",
                        Route: "/hrms/leaves",
                        Icon: "CalendarOff",
                        SortOrder: 2
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "hrms-performance",
                NameEn: "Performance",
                NameAr: "الأداء",
                Route: "/hrms/performance",
                Icon: "TrendingUp",
                SortOrder: 4
            ),
        }.AsReadOnly();
}

public sealed class MockInventoryMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Inventory";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "mock-inventory",
            NameEn: "Inventory",
            NameAr: "المخزون",
            Icon: "Package",
            SortOrder: 12,
            ColorHue: 30,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            FeatureFlag: "Modules.Inventory",
            ContextScope: WorkspaceContextScope.TenantOnly,
            HomeRoute: "/inventory"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "inventory-dashboard",
                NameEn: "Dashboard",
                NameAr: "الرئيسية",
                Route: "/inventory",
                Icon: "LayoutDashboard",
                SortOrder: 1
            ),
            new(
                Slug: "inventory-catalog",
                NameEn: "Catalog",
                NameAr: "الكتالوج",
                Icon: "Archive",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "inventory-products",
                        NameEn: "Products",
                        NameAr: "المنتجات",
                        Route: "/inventory/products",
                        Icon: "Box",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "inventory-categories",
                        NameEn: "Categories",
                        NameAr: "التصنيفات",
                        Route: "/inventory/categories",
                        Icon: "Tag",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "inventory-brands",
                        NameEn: "Brands",
                        NameAr: "العلامات التجارية",
                        Route: "/inventory/brands",
                        Icon: "Bookmark",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "inventory-stock",
                NameEn: "Stock",
                NameAr: "المخزون",
                Icon: "Warehouse",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "inventory-stock-levels",
                        NameEn: "Stock Levels",
                        NameAr: "مستويات المخزون",
                        Route: "/inventory/stock",
                        Icon: "BarChart2",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "inventory-transfers",
                        NameEn: "Transfers",
                        NameAr: "التحويلات",
                        Route: "/inventory/transfers",
                        Icon: "ArrowLeftRight",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "inventory-adjustments",
                        NameEn: "Adjustments",
                        NameAr: "التعديلات",
                        Route: "/inventory/adjustments",
                        Icon: "SlidersHorizontal",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "inventory-suppliers",
                NameEn: "Suppliers",
                NameAr: "الموردين",
                Route: "/inventory/suppliers",
                Icon: "Truck",
                SortOrder: 4
            ),
        }.AsReadOnly();
}

public sealed class MockAccountingMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Accounting";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "mock-accounting",
            NameEn: "Accounting",
            NameAr: "المحاسبة",
            Icon: "Calculator",
            SortOrder: 13,
            ColorHue: 210,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            FeatureFlag: "Modules.Accounting",
            ContextScope: WorkspaceContextScope.TenantOnly,
            HomeRoute: "/accounting"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "accounting-dashboard",
                NameEn: "Dashboard",
                NameAr: "الرئيسية",
                Route: "/accounting",
                Icon: "LayoutDashboard",
                SortOrder: 1
            ),
            new(
                Slug: "accounting-receivables",
                NameEn: "Receivables",
                NameAr: "الذمم المدينة",
                Icon: "ArrowDownCircle",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "accounting-invoices",
                        NameEn: "Invoices",
                        NameAr: "الفواتير",
                        Route: "/accounting/invoices",
                        Icon: "FileText",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "accounting-payments-in",
                        NameEn: "Received Payments",
                        NameAr: "المدفوعات المستلمة",
                        Route: "/accounting/payments-in",
                        Icon: "CircleDollarSign",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "accounting-credit-notes",
                        NameEn: "Credit Notes",
                        NameAr: "إشعارات الدائن",
                        Route: "/accounting/credit-notes",
                        Icon: "FileMinus",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "accounting-payables",
                NameEn: "Payables",
                NameAr: "الذمم الدائنة",
                Icon: "ArrowUpCircle",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "accounting-bills",
                        NameEn: "Bills",
                        NameAr: "الفواتير الواردة",
                        Route: "/accounting/bills",
                        Icon: "Receipt",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "accounting-payments-out",
                        NameEn: "Sent Payments",
                        NameAr: "المدفوعات المرسلة",
                        Route: "/accounting/payments-out",
                        Icon: "Send",
                        SortOrder: 2
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "accounting-reports",
                NameEn: "Reports",
                NameAr: "التقارير",
                Icon: "BarChart3",
                SortOrder: 4,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "accounting-profit-loss",
                        NameEn: "Profit & Loss",
                        NameAr: "الأرباح والخسائر",
                        Route: "/accounting/reports/profit-loss",
                        Icon: "TrendingUp",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "accounting-balance-sheet",
                        NameEn: "Balance Sheet",
                        NameAr: "الميزانية العمومية",
                        Route: "/accounting/reports/balance-sheet",
                        Icon: "Scale",
                        SortOrder: 2
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}

public sealed class MockPayrollMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Payroll";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "mock-payroll",
            NameEn: "Payroll",
            NameAr: "الرواتب",
            Icon: "Banknote",
            SortOrder: 14,
            ColorHue: 330,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            FeatureFlag: "Modules.Payroll",
            ContextScope: WorkspaceContextScope.TenantOnly,
            HomeRoute: "/payroll"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "payroll-dashboard",
                NameEn: "Dashboard",
                NameAr: "الرئيسية",
                Route: "/payroll",
                Icon: "LayoutDashboard",
                SortOrder: 1
            ),
            new(
                Slug: "payroll-processing",
                NameEn: "Processing",
                NameAr: "المعالجة",
                Icon: "Workflow",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "payroll-salary",
                        NameEn: "Salary Slips",
                        NameAr: "مسيرات الرواتب",
                        Route: "/payroll/salary",
                        Icon: "Banknote",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "payroll-run",
                        NameEn: "Run Payroll",
                        NameAr: "تشغيل الرواتب",
                        Route: "/payroll/run",
                        Icon: "Play",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "payroll-advances",
                        NameEn: "Advances",
                        NameAr: "السلف",
                        Route: "/payroll/advances",
                        Icon: "ArrowUpRight",
                        SortOrder: 3
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "payroll-deductions",
                NameEn: "Deductions",
                NameAr: "الخصومات",
                Icon: "Minus",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "payroll-social-insurance",
                        NameEn: "Social Insurance",
                        NameAr: "التأمينات الاجتماعية",
                        Route: "/payroll/social-insurance",
                        Icon: "Shield",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "payroll-taxes",
                        NameEn: "Taxes",
                        NameAr: "الضرائب",
                        Route: "/payroll/taxes",
                        Icon: "Percent",
                        SortOrder: 2
                    ),
                }.AsReadOnly()
            ),
            new(
                Slug: "payroll-reports",
                NameEn: "Reports",
                NameAr: "التقارير",
                Route: "/payroll/reports",
                Icon: "BarChart3",
                SortOrder: 4
            ),
        }.AsReadOnly();
}
