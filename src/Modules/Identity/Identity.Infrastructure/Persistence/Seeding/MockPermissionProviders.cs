using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

// ═══════════════════════════════════════════════════════════════════════════════
// Mock Module Permission Providers
// Provides realistic permission definitions for mock modules (CRM, HRMS,
// Inventory, Accounting, Payroll) to enable full dynamic testing of the
// permission/role/tenant assignment UIs without real module deployment.
// Each provider is registered in Identity.Infrastructure DI alongside the
// real IdentityPermissionProvider and the Entitlements provider.
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Mock permission provider for the CRM module.
/// Covers contacts, leads, deals, pipelines, accounts, activities, and reports.
/// </summary>
public sealed class MockCrmPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "CRM";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ CONTACTS ═══
            new("crm-contacts", "view",
                "View the list of CRM contacts.",
                "عرض قائمة جهات اتصال CRM.",
                "View Contacts", "عرض جهات الاتصال",
                "Contacts", "CRM", "Modules.CRM"),
            new("crm-contacts", "create",
                "Create new CRM contact records.",
                "إنشاء سجلات جهات اتصال CRM جديدة.",
                "Create Contact", "إنشاء جهة اتصال",
                "Contacts", "CRM", "Modules.CRM"),
            new("crm-contacts", "update",
                "Edit existing CRM contact details.",
                "تعديل تفاصيل جهات اتصال CRM الحالية.",
                "Update Contact", "تعديل جهة اتصال",
                "Contacts", "CRM", "Modules.CRM"),
            new("crm-contacts", "delete",
                "Delete a CRM contact record.",
                "حذف سجل جهة اتصال CRM.",
                "Delete Contact", "حذف جهة اتصال",
                "Contacts", "CRM", "Modules.CRM"),

            // ═══ LEADS ═══
            new("crm-leads", "view",
                "View the list of sales leads.",
                "عرض قائمة العملاء المحتملين.",
                "View Leads", "عرض العملاء المحتملين",
                "Leads", "CRM", "Modules.CRM"),
            new("crm-leads", "create",
                "Create new sales lead records.",
                "إنشاء سجلات عملاء محتملين جديدة.",
                "Create Lead", "إنشاء عميل محتمل",
                "Leads", "CRM", "Modules.CRM"),
            new("crm-leads", "update",
                "Edit and qualify existing leads.",
                "تعديل وتأهيل العملاء المحتملين الحاليين.",
                "Update Lead", "تعديل عميل محتمل",
                "Leads", "CRM", "Modules.CRM"),
            new("crm-leads", "delete",
                "Delete a lead record.",
                "حذف سجل عميل محتمل.",
                "Delete Lead", "حذف عميل محتمل",
                "Leads", "CRM", "Modules.CRM"),
            new("crm-leads", "convert",
                "Convert a lead into a deal or account.",
                "تحويل عميل محتمل إلى صفقة أو حساب.",
                "Convert Lead", "تحويل عميل محتمل",
                "Leads", "CRM", "Modules.CRM"),

            // ═══ DEALS ═══
            new("crm-deals", "view",
                "View sales deals and pipeline stages.",
                "عرض صفقات المبيعات ومراحل خط الأنابيب.",
                "View Deals", "عرض الصفقات",
                "Deals", "CRM", "Modules.CRM"),
            new("crm-deals", "create",
                "Create new deal records.",
                "إنشاء سجلات صفقات جديدة.",
                "Create Deal", "إنشاء صفقة",
                "Deals", "CRM", "Modules.CRM"),
            new("crm-deals", "update",
                "Edit deal details and advance pipeline stages.",
                "تعديل تفاصيل الصفقة وتقديم مراحل خط الأنابيب.",
                "Update Deal", "تعديل صفقة",
                "Deals", "CRM", "Modules.CRM"),
            new("crm-deals", "delete",
                "Delete a deal record.",
                "حذف سجل صفقة.",
                "Delete Deal", "حذف صفقة",
                "Deals", "CRM", "Modules.CRM"),

            // ═══ ACTIVITIES ═══
            new("crm-activities", "view",
                "View calls, meetings, and task activities.",
                "عرض المكالمات والاجتماعات وأنشطة المهام.",
                "View Activities", "عرض الأنشطة",
                "Activities", "CRM", "Modules.CRM"),
            new("crm-activities", "create",
                "Log new activities against contacts or deals.",
                "تسجيل أنشطة جديدة مقابل جهات الاتصال أو الصفقات.",
                "Create Activity", "إنشاء نشاط",
                "Activities", "CRM", "Modules.CRM"),
            new("crm-activities", "update",
                "Edit or reschedule logged activities.",
                "تعديل أو إعادة جدولة الأنشطة المسجلة.",
                "Update Activity", "تعديل نشاط",
                "Activities", "CRM", "Modules.CRM"),

            // ═══ REPORTS ═══
            new("crm-reports", "view",
                "View CRM analytics and sales reports.",
                "عرض تحليلات CRM وتقارير المبيعات.",
                "View Reports", "عرض التقارير",
                "CRM Reports", "CRM", "Modules.CRM"),
            new("crm-reports", "export",
                "Export CRM reports as CSV or PDF.",
                "تصدير تقارير CRM بصيغة CSV أو PDF.",
                "Export Reports", "تصدير التقارير",
                "CRM Reports", "CRM", "Modules.CRM"),
        }.AsReadOnly();
}

/// <summary>
/// Mock permission provider for the HRMS module.
/// Covers employees, departments, attendance, leave, payroll-hr, and performance.
/// </summary>
public sealed class MockHrmsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "HRMS";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ EMPLOYEES ═══
            new("hr-employees", "view",
                "View the employee directory and profiles.",
                "عرض دليل الموظفين والملفات الشخصية.",
                "View Employees", "عرض الموظفين",
                "Employee Management", "HRMS", "Modules.HRMS"),
            new("hr-employees", "create",
                "Onboard new employees into the system.",
                "تسجيل موظفين جدد في النظام.",
                "Create Employee", "إنشاء موظف",
                "Employee Management", "HRMS", "Modules.HRMS"),
            new("hr-employees", "update",
                "Edit employee records and personal details.",
                "تعديل سجلات الموظفين والتفاصيل الشخصية.",
                "Update Employee", "تعديل موظف",
                "Employee Management", "HRMS", "Modules.HRMS"),
            new("hr-employees", "delete",
                "Offboard or remove an employee record.",
                "إلغاء تسجيل أو إزالة سجل موظف.",
                "Delete Employee", "حذف موظف",
                "Employee Management", "HRMS", "Modules.HRMS"),

            // ═══ DEPARTMENTS ═══
            new("hr-departments", "view",
                "View the organizational department structure.",
                "عرض هيكل الأقسام التنظيمية.",
                "View Departments", "عرض الأقسام",
                "Organization", "HRMS", "Modules.HRMS"),
            new("hr-departments", "create",
                "Create new departments in the organization chart.",
                "إنشاء أقسام جديدة في المخطط التنظيمي.",
                "Create Department", "إنشاء قسم",
                "Organization", "HRMS", "Modules.HRMS"),
            new("hr-departments", "update",
                "Rename or restructure department hierarchies.",
                "إعادة تسمية أو إعادة هيكلة التسلسلات الهرمية للأقسام.",
                "Update Department", "تعديل قسم",
                "Organization", "HRMS", "Modules.HRMS"),
            new("hr-departments", "delete",
                "Remove a department and reassign its members.",
                "إزالة قسم وإعادة تعيين أعضائه.",
                "Delete Department", "حذف قسم",
                "Organization", "HRMS", "Modules.HRMS"),

            // ═══ ATTENDANCE ═══
            new("hr-attendance", "view",
                "View attendance records and work-hour summaries.",
                "عرض سجلات الحضور وملخصات ساعات العمل.",
                "View Attendance", "عرض الحضور",
                "Attendance", "HRMS", "Modules.HRMS"),
            new("hr-attendance", "manage",
                "Approve, correct, or override attendance entries.",
                "الموافقة على إدخالات الحضور أو تصحيحها أو تجاوزها.",
                "Manage Attendance", "إدارة الحضور",
                "Attendance", "HRMS", "Modules.HRMS"),

            // ═══ LEAVE MANAGEMENT ═══
            new("hr-leave", "view",
                "View leave requests and leave balances.",
                "عرض طلبات الإجازات وأرصدة الإجازات.",
                "View Leave", "عرض الإجازات",
                "Leave Management", "HRMS", "Modules.HRMS"),
            new("hr-leave", "apply",
                "Submit leave requests on behalf of employees.",
                "تقديم طلبات إجازة نيابةً عن الموظفين.",
                "Apply Leave", "تقديم طلب إجازة",
                "Leave Management", "HRMS", "Modules.HRMS"),
            new("hr-leave", "approve",
                "Approve or reject submitted leave requests.",
                "الموافقة على طلبات الإجازة المقدمة أو رفضها.",
                "Approve Leave", "الموافقة على الإجازة",
                "Leave Management", "HRMS", "Modules.HRMS"),

            // ═══ PERFORMANCE ═══
            new("hr-performance", "view",
                "View performance appraisals and KPI reviews.",
                "عرض تقييمات الأداء ومراجعات مؤشرات الأداء.",
                "View Performance", "عرض الأداء",
                "Performance", "HRMS", "Modules.HRMS"),
            new("hr-performance", "manage",
                "Create and submit performance review cycles.",
                "إنشاء وتقديم دورات مراجعة الأداء.",
                "Manage Performance", "إدارة الأداء",
                "Performance", "HRMS", "Modules.HRMS"),

            // ═══ REPORTS ═══
            new("hr-reports", "view",
                "View HR analytics, headcount, and workforce reports.",
                "عرض تحليلات الموارد البشرية وتقارير القوى العاملة.",
                "View HR Reports", "عرض تقارير الموارد البشرية",
                "HR Reports", "HRMS", "Modules.HRMS"),
            new("hr-reports", "export",
                "Export HR reports to CSV or PDF.",
                "تصدير تقارير الموارد البشرية إلى CSV أو PDF.",
                "Export HR Reports", "تصدير تقارير الموارد البشرية",
                "HR Reports", "HRMS", "Modules.HRMS"),
        }.AsReadOnly();
}

/// <summary>
/// Mock permission provider for the Inventory module.
/// Covers products, categories, stock, warehouses, purchase orders, and reports.
/// </summary>
public sealed class MockInventoryPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Inventory";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ PRODUCTS ═══
            new("inv-products", "view",
                "View the product catalog and stock levels.",
                "عرض كتالوج المنتجات ومستويات المخزون.",
                "View Products", "عرض المنتجات",
                "Products", "Inventory", "Modules.Inventory"),
            new("inv-products", "create",
                "Add new products to the catalog.",
                "إضافة منتجات جديدة إلى الكتالوج.",
                "Create Product", "إنشاء منتج",
                "Products", "Inventory", "Modules.Inventory"),
            new("inv-products", "update",
                "Edit product details, pricing, and attributes.",
                "تعديل تفاصيل المنتج والتسعير والسمات.",
                "Update Product", "تعديل منتج",
                "Products", "Inventory", "Modules.Inventory"),
            new("inv-products", "delete",
                "Archive or delete a product record.",
                "أرشفة أو حذف سجل منتج.",
                "Delete Product", "حذف منتج",
                "Products", "Inventory", "Modules.Inventory"),

            // ═══ STOCK MANAGEMENT ═══
            new("inv-stock", "view",
                "View current stock levels across all warehouses.",
                "عرض مستويات المخزون الحالية في جميع المستودعات.",
                "View Stock", "عرض المخزون",
                "Stock Management", "Inventory", "Modules.Inventory"),
            new("inv-stock", "adjust",
                "Manually adjust stock quantities and log reasons.",
                "ضبط كميات المخزون يدوياً وتسجيل الأسباب.",
                "Adjust Stock", "ضبط المخزون",
                "Stock Management", "Inventory", "Modules.Inventory"),
            new("inv-stock", "transfer",
                "Transfer stock between warehouse locations.",
                "نقل المخزون بين مواقع المستودعات.",
                "Transfer Stock", "نقل المخزون",
                "Stock Management", "Inventory", "Modules.Inventory"),

            // ═══ WAREHOUSES ═══
            new("inv-warehouses", "view",
                "View warehouse locations and capacities.",
                "عرض مواقع المستودعات وطاقاتها.",
                "View Warehouses", "عرض المستودعات",
                "Warehouses", "Inventory", "Modules.Inventory"),
            new("inv-warehouses", "create",
                "Register new warehouse locations.",
                "تسجيل مواقع مستودعات جديدة.",
                "Create Warehouse", "إنشاء مستودع",
                "Warehouses", "Inventory", "Modules.Inventory"),
            new("inv-warehouses", "update",
                "Edit warehouse details and storage zones.",
                "تعديل تفاصيل المستودع ومناطق التخزين.",
                "Update Warehouse", "تعديل مستودع",
                "Warehouses", "Inventory", "Modules.Inventory"),

            // ═══ PURCHASE ORDERS ═══
            new("inv-purchase-orders", "view",
                "View purchase orders and their fulfillment status.",
                "عرض أوامر الشراء وحالة تنفيذها.",
                "View Purchase Orders", "عرض أوامر الشراء",
                "Purchasing", "Inventory", "Modules.Inventory"),
            new("inv-purchase-orders", "create",
                "Create new purchase orders with suppliers.",
                "إنشاء أوامر شراء جديدة مع الموردين.",
                "Create Purchase Order", "إنشاء أمر شراء",
                "Purchasing", "Inventory", "Modules.Inventory"),
            new("inv-purchase-orders", "approve",
                "Approve or reject pending purchase orders.",
                "الموافقة على أوامر الشراء المعلقة أو رفضها.",
                "Approve Purchase Order", "الموافقة على أمر شراء",
                "Purchasing", "Inventory", "Modules.Inventory"),

            // ═══ REPORTS ═══
            new("inv-reports", "view",
                "View inventory analytics, turnover, and valuation reports.",
                "عرض تحليلات المخزون ودوران المخزون وتقارير التقييم.",
                "View Inventory Reports", "عرض تقارير المخزون",
                "Inventory Reports", "Inventory", "Modules.Inventory"),
            new("inv-reports", "export",
                "Export inventory reports to CSV or Excel.",
                "تصدير تقارير المخزون إلى CSV أو Excel.",
                "Export Inventory Reports", "تصدير تقارير المخزون",
                "Inventory Reports", "Inventory", "Modules.Inventory"),
        }.AsReadOnly();
}

/// <summary>
/// Mock permission provider for the Accounting module.
/// Covers chart of accounts, journals, invoices, payments, and financial reports.
/// </summary>
public sealed class MockAccountingPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Accounting";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ CHART OF ACCOUNTS ═══
            new("acc-chart-of-accounts", "view",
                "View the chart of accounts and account balances.",
                "عرض دليل الحسابات وأرصدة الحسابات.",
                "View Chart of Accounts", "عرض دليل الحسابات",
                "Chart of Accounts", "Accounting", "Modules.Accounting"),
            new("acc-chart-of-accounts", "create",
                "Create new GL accounts in the chart.",
                "إنشاء حسابات دفتر أستاذ عام جديدة في الدليل.",
                "Create Account", "إنشاء حساب",
                "Chart of Accounts", "Accounting", "Modules.Accounting"),
            new("acc-chart-of-accounts", "update",
                "Edit GL account details and classifications.",
                "تعديل تفاصيل حساب دفتر الأستاذ وتصنيفاته.",
                "Update Account", "تعديل حساب",
                "Chart of Accounts", "Accounting", "Modules.Accounting"),

            // ═══ JOURNAL ENTRIES ═══
            new("acc-journals", "view",
                "View journal entries and posting history.",
                "عرض قيود اليومية وتاريخ الترحيل.",
                "View Journals", "عرض اليوميات",
                "Journal Entries", "Accounting", "Modules.Accounting"),
            new("acc-journals", "create",
                "Create manual journal entries.",
                "إنشاء قيود يومية يدوية.",
                "Create Journal Entry", "إنشاء قيد يومية",
                "Journal Entries", "Accounting", "Modules.Accounting"),
            new("acc-journals", "post",
                "Post or reverse draft journal entries.",
                "ترحيل أو عكس قيود اليومية المسودة.",
                "Post Journal Entry", "ترحيل قيد يومية",
                "Journal Entries", "Accounting", "Modules.Accounting"),

            // ═══ INVOICES & BILLING ═══
            new("acc-invoices", "view",
                "View customer invoices and billing records.",
                "عرض فواتير العملاء وسجلات الفوترة.",
                "View Invoices", "عرض الفواتير",
                "Invoicing", "Accounting", "Modules.Accounting"),
            new("acc-invoices", "create",
                "Issue new customer invoices.",
                "إصدار فواتير عملاء جديدة.",
                "Create Invoice", "إنشاء فاتورة",
                "Invoicing", "Accounting", "Modules.Accounting"),
            new("acc-invoices", "update",
                "Edit draft invoices before sending.",
                "تعديل مسودات الفواتير قبل الإرسال.",
                "Update Invoice", "تعديل فاتورة",
                "Invoicing", "Accounting", "Modules.Accounting"),
            new("acc-invoices", "void",
                "Void or credit posted invoices.",
                "إلغاء أو رد الفواتير المرحلة.",
                "Void Invoice", "إلغاء فاتورة",
                "Invoicing", "Accounting", "Modules.Accounting"),

            // ═══ PAYMENTS ═══
            new("acc-payments", "view",
                "View payment records and reconciliation status.",
                "عرض سجلات المدفوعات وحالة التسوية.",
                "View Payments", "عرض المدفوعات",
                "Payments", "Accounting", "Modules.Accounting"),
            new("acc-payments", "create",
                "Record customer payments and receipts.",
                "تسجيل مدفوعات العملاء والإيصالات.",
                "Record Payment", "تسجيل دفعة",
                "Payments", "Accounting", "Modules.Accounting"),
            new("acc-payments", "reconcile",
                "Reconcile bank statements against ledger entries.",
                "تسوية كشوف الحساب البنكية مع قيود دفتر الأستاذ.",
                "Reconcile Payments", "تسوية المدفوعات",
                "Payments", "Accounting", "Modules.Accounting"),

            // ═══ FINANCIAL REPORTS ═══
            new("acc-reports", "view",
                "View P&L, balance sheet, and cash-flow reports.",
                "عرض تقارير الأرباح والخسائر والميزانية العمومية والتدفق النقدي.",
                "View Financial Reports", "عرض التقارير المالية",
                "Financial Reports", "Accounting", "Modules.Accounting"),
            new("acc-reports", "export",
                "Export financial statements to PDF or Excel.",
                "تصدير القوائم المالية إلى PDF أو Excel.",
                "Export Financial Reports", "تصدير التقارير المالية",
                "Financial Reports", "Accounting", "Modules.Accounting"),
        }.AsReadOnly();
}

/// <summary>
/// Mock permission provider for the Payroll module.
/// Covers salary structures, payroll runs, payslips, deductions, and reports.
/// </summary>
public sealed class MockPayrollPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Payroll";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ SALARY STRUCTURES ═══
            new("pay-salary-structures", "view",
                "View salary structures and compensation bands.",
                "عرض هياكل الرواتب وفئات التعويضات.",
                "View Salary Structures", "عرض هياكل الرواتب",
                "Salary Configuration", "Payroll", "Modules.Payroll"),
            new("pay-salary-structures", "create",
                "Define new salary structures and pay scales.",
                "تحديد هياكل رواتب ومقاييس أجور جديدة.",
                "Create Salary Structure", "إنشاء هيكل راتب",
                "Salary Configuration", "Payroll", "Modules.Payroll"),
            new("pay-salary-structures", "update",
                "Edit salary structure components and allowances.",
                "تعديل مكونات هيكل الراتب والبدلات.",
                "Update Salary Structure", "تعديل هيكل راتب",
                "Salary Configuration", "Payroll", "Modules.Payroll"),

            // ═══ PAYROLL RUNS ═══
            new("pay-runs", "view",
                "View payroll run history and processing status.",
                "عرض سجل تشغيل الرواتب وحالة المعالجة.",
                "View Payroll Runs", "عرض تشغيلات الرواتب",
                "Payroll Processing", "Payroll", "Modules.Payroll"),
            new("pay-runs", "create",
                "Initiate a new payroll processing run.",
                "بدء تشغيل معالجة رواتب جديد.",
                "Run Payroll", "تشغيل الرواتب",
                "Payroll Processing", "Payroll", "Modules.Payroll"),
            new("pay-runs", "approve",
                "Review and approve payroll runs before bank transfer.",
                "مراجعة واعتماد تشغيلات الرواتب قبل التحويل البنكي.",
                "Approve Payroll", "اعتماد الرواتب",
                "Payroll Processing", "Payroll", "Modules.Payroll"),
            new("pay-runs", "reverse",
                "Reverse or void an incorrectly processed payroll run.",
                "عكس أو إلغاء تشغيل رواتب تمت معالجته بشكل غير صحيح.",
                "Reverse Payroll", "عكس الرواتب",
                "Payroll Processing", "Payroll", "Modules.Payroll"),

            // ═══ PAYSLIPS ═══
            new("pay-payslips", "view",
                "View employee payslips and earnings breakdown.",
                "عرض كشوف رواتب الموظفين وتفصيل الأرباح.",
                "View Payslips", "عرض كشوف الرواتب",
                "Payslips", "Payroll", "Modules.Payroll"),
            new("pay-payslips", "send",
                "Send payslips to employees via email or portal.",
                "إرسال كشوف الرواتب إلى الموظفين عبر البريد الإلكتروني أو البوابة.",
                "Send Payslips", "إرسال كشوف الرواتب",
                "Payslips", "Payroll", "Modules.Payroll"),

            // ═══ DEDUCTIONS & BENEFITS ═══
            new("pay-deductions", "view",
                "View salary deductions, benefits, and tax withholdings.",
                "عرض الخصومات من الرواتب والمزايا واستقطاعات الضرائب.",
                "View Deductions", "عرض الخصومات",
                "Deductions & Benefits", "Payroll", "Modules.Payroll"),
            new("pay-deductions", "manage",
                "Configure recurring deductions and benefit schemes.",
                "تكوين الخصومات المتكررة وخطط المزايا.",
                "Manage Deductions", "إدارة الخصومات",
                "Deductions & Benefits", "Payroll", "Modules.Payroll"),

            // ═══ REPORTS ═══
            new("pay-reports", "view",
                "View payroll cost analysis and statutory reports.",
                "عرض تحليل تكاليف الرواتب والتقارير القانونية.",
                "View Payroll Reports", "عرض تقارير الرواتب",
                "Payroll Reports", "Payroll", "Modules.Payroll"),
            new("pay-reports", "export",
                "Export payroll reports and bank transfer files.",
                "تصدير تقارير الرواتب وملفات التحويل البنكي.",
                "Export Payroll Reports", "تصدير تقارير الرواتب",
                "Payroll Reports", "Payroll", "Modules.Payroll"),
        }.AsReadOnly();
}
