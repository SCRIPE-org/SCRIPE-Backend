using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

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
                Slug: "crm-customers",
                NameEn: "Customers",
                NameAr: "العملاء",
                Route: "/crm/customers",
                Icon: "Users",
                SortOrder: 2
            ),
            new(
                Slug: "crm-leads",
                NameEn: "Leads",
                NameAr: "العملاء المحتملين",
                Route: "/crm/leads",
                Icon: "Target",
                SortOrder: 3
            )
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
                Slug: "hrms-employees",
                NameEn: "Employees",
                NameAr: "الموظفين",
                Route: "/hrms/employees",
                Icon: "Users",
                SortOrder: 2
            )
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
                Slug: "inventory-products",
                NameEn: "Products",
                NameAr: "المنتجات",
                Route: "/inventory/products",
                Icon: "Box",
                SortOrder: 2
            )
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
                SortOrder: 1,
                FeatureFlag: "Modules.Accounting"
            ),
            new(
                Slug: "accounting-invoices",
                NameEn: "Invoices",
                NameAr: "الفواتير",
                Route: "/accounting/invoices",
                Icon: "FileText",
                SortOrder: 2,
                FeatureFlag: "Modules.Accounting"
            )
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
                SortOrder: 1,
                FeatureFlag: "Modules.Payroll"
            ),
            new(
                Slug: "payroll-salary",
                NameEn: "Salary Slips",
                NameAr: "مسيرات الرواتب",
                Route: "/payroll/salary",
                Icon: "Banknote",
                SortOrder: 2,
                FeatureFlag: "Modules.Payroll"
            )
        }.AsReadOnly();
}
