using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

// ═══════════════════════════════════════════════════════════════════════════
//  MOCK MODULE FEATURE PROVIDERS  —  Development / Testing Only
//
//  Declares edition-gating features for the 5 mock business modules.
//  Each provider follows the same IModuleFeatureProvider contract so that
//  FeatureSeeder discovers and seeds them automatically at startup.
//
//  Registered as singletons in Identity.Infrastructure DependencyInjection.cs.
//  Consumed by EditionSeeder to populate Free/Standard/Enterprise feature values.
//
//  Feature key convention: Modules.{Name}.Enabled (Boolean)
//                          Modules.{Name}.{Quota}  (Numeric, -1 = unlimited)
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>CRM mock module feature provider.</summary>
public sealed class MockCrmFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "CRM";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Modules.CRM.Enabled", "CRM Module", "وحدة إدارة علاقات العملاء",
            "Enable Customer Relationship Management module", null, "Boolean", "false", "Modules", 1000),

        new("Modules.CRM.Contacts.Max", "Max CRM Contacts", "الحد الأقصى لجهات الاتصال",
            "Maximum contacts per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 1001),

        new("Modules.CRM.Leads.Enabled", "CRM Leads", "إدارة العملاء المحتملين",
            "Enable lead management in CRM", null, "Boolean", "false", "Modules", 1002),

        new("Modules.CRM.Pipelines.Enabled", "CRM Pipelines", "خطوط مبيعات CRM",
            "Enable sales pipeline management in CRM", null, "Boolean", "false", "Modules", 1003),

        new("Modules.CRM.Reports.Enabled", "CRM Reports", "تقارير CRM",
            "Enable CRM analytics and reporting", null, "Boolean", "false", "Modules", 1004),
    ];
}

/// <summary>HRMS mock module feature provider.</summary>
public sealed class MockHrmsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "HRMS";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Modules.HRMS.Enabled", "HRMS Module", "وحدة إدارة الموارد البشرية",
            "Enable Human Resource Management System module", null, "Boolean", "false", "Modules", 1100),

        new("Modules.HRMS.Employees.Max", "Max Employees", "الحد الأقصى للموظفين",
            "Maximum employees per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 1101),

        new("Modules.HRMS.Payroll.Enabled", "HRMS Payroll Processing", "معالجة رواتب HRMS",
            "Enable payroll processing within HRMS", null, "Boolean", "false", "Modules", 1102),

        new("Modules.HRMS.Attendance.Enabled", "Attendance Tracking", "تتبع الحضور",
            "Enable attendance and time tracking", null, "Boolean", "false", "Modules", 1103),

        new("Modules.HRMS.Performance.Enabled", "Performance Reviews", "تقييم الأداء",
            "Enable employee performance review module", null, "Boolean", "false", "Modules", 1104),
    ];
}

/// <summary>Inventory mock module feature provider.</summary>
public sealed class MockInventoryFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Inventory";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Modules.Inventory.Enabled", "Inventory Module", "وحدة إدارة المخزون",
            "Enable Inventory Management module", null, "Boolean", "false", "Modules", 1200),

        new("Modules.Inventory.Products.Max", "Max Products", "الحد الأقصى للمنتجات",
            "Maximum products per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 1201),

        new("Modules.Inventory.Warehouses.Enabled", "Multi-Warehouse", "مستودعات متعددة",
            "Enable multi-warehouse management", null, "Boolean", "false", "Modules", 1202),

        new("Modules.Inventory.StockAlerts.Enabled", "Stock Alerts", "تنبيهات المخزون",
            "Enable low-stock alerts and notifications", null, "Boolean", "false", "Modules", 1203),

        new("Modules.Inventory.Reports.Enabled", "Inventory Reports", "تقارير المخزون",
            "Enable inventory analytics and reporting", null, "Boolean", "false", "Modules", 1204),
    ];
}

/// <summary>Accounting mock module feature provider.</summary>
public sealed class MockAccountingFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Accounting";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Modules.Accounting.Enabled", "Accounting Module", "وحدة المحاسبة",
            "Enable Accounting module", null, "Boolean", "false", "Modules", 1300),

        new("Modules.Accounting.Invoices.Max", "Max Invoices/Month", "الحد الأقصى للفواتير شهرياً",
            "Maximum invoices per tenant per month (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 1301),

        new("Modules.Accounting.MultiCurrency.Enabled", "Multi-Currency", "عملات متعددة",
            "Enable multi-currency transaction support", null, "Boolean", "false", "Modules", 1302),

        new("Modules.Accounting.TaxReporting.Enabled", "Tax Reporting", "تقارير الضرائب",
            "Enable tax calculation and reporting", null, "Boolean", "false", "Modules", 1303),

        new("Modules.Accounting.Reports.Enabled", "Financial Reports", "التقارير المالية",
            "Enable financial analytics and reporting (P&L, balance sheet)", null, "Boolean", "false", "Modules", 1304),
    ];
}

/// <summary>Payroll mock module feature provider.</summary>
public sealed class MockPayrollFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Payroll";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Modules.Payroll.Enabled", "Payroll Module", "وحدة الرواتب",
            "Enable Payroll module", null, "Boolean", "false", "Modules", 1400),

        new("Modules.Payroll.Employees.Max", "Max Payroll Employees", "الحد الأقصى لموظفي الرواتب",
            "Maximum employees on payroll per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 1401),

        new("Modules.Payroll.DirectDeposit.Enabled", "Direct Deposit", "الإيداع المباشر",
            "Enable direct bank deposit for salary disbursement", null, "Boolean", "false", "Modules", 1402),

        new("Modules.Payroll.TaxFiling.Enabled", "Tax Filing", "تقديم الضرائب",
            "Enable automated tax filing integration", null, "Boolean", "false", "Modules", 1403),

        new("Modules.Payroll.Reports.Enabled", "Payroll Reports", "تقارير الرواتب",
            "Enable payroll analytics and reporting", null, "Boolean", "false", "Modules", 1404),
    ];
}
