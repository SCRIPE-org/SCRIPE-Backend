using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Finance and engineering departmental role template definitions for development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static IReadOnlyList<(
        string Suffix,
        string NameEn,
        string NameAr,
        string DescEn,
        string DescAr,
        Func<Permission, bool> Selector
    )> GetFinanceAndEngRoleTemplates() =>
        [
            // Finance & Billing
            (
                "FINANCE",
                "Finance & Billing Officer",
                "مسؤول الحسابات والمالية",
                "Manages receivables, payment entries, invoices, and catalog pricing without facility mutations",
                "إدارة المستحقات وسندات القبض والفواتير وعروض الأسعار دون تعديل المنشآت",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.StartsWith("catalog-pricing.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
                    || (
                        (
                            p.Resource == "contacts"
                            || p.Resource == "organization-profiles"
                            || p.Resource == "contact-points"
                        )
                        && p.Action == "view"
                    )
            ),
            (
                "REVENUE_MGR",
                "Revenue & Accounts Receivable Manager",
                "مدير الإيرادات والمستحقات المالية",
                "Tracks cash flow, booking revenue reconciliation, and unallocated deposits",
                "متابعة التدفقات المالية وتسوية إيرادات الحجوزات والمدفوعات المعلقة",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
                    || p.Resource.StartsWith("catalog-pricing.", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "PAYROLL_OFFICER",
                "Staff Payroll & Compensation Officer",
                "مسؤول الرواتب ومستحقات الكوادر",
                "Calculates staff coaching hours, attendance, and monthly salary disbursement",
                "احتساب ساعات التدريب والبدلات وإعداد مسيرات الرواتب",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "staff-members"
                    || p.Resource == "transactions"
                    || p.Resource == "payroll"
                    || p.Resource == "compensation"
                    || p.Resource == "compensation-components"
                    || p.Resource == "employment-contracts"
                    || (p.Resource == "hrms-overview" && p.Action == "view")
                    || (p.Resource == "hrms-reports" && p.Action == "view")
                    || (p.Resource == "attendance-records" && p.Action == "view")
                    || (p.Resource == "leave-requests" && p.Action == "view")
                    || (p.Resource == "leave-balances" && p.Action == "view")
                    || p.Resource == "branches" && p.Action == "scope-override"
            ),
            (
                "BILLING_AUDITOR",
                "Invoicing & Billing Auditor",
                "مراجع الحسابات والفواتير",
                "Audits invoice line items, tax compliance, and refunds without write permissions",
                "تدقيق بنود الفواتير والضرائب والتسويات دون صلاحيات تعديل",
                p =>
                    (
                        p.Resource == "invoices"
                        || p.Resource == "transactions"
                        || p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    )
                    && p.Action == "view"
            ),
            (
                "TAX_ACCOUNTANT",
                "Tax & Statutory Compliance Accountant",
                "محاسب الضرائب والتقارير المالية القانونية",
                "Prepares VAT returns, electronic invoices, and tax deduction statements",
                "إعداد الإقرارات الضريبية والفواتير الإلكترونية وسجلات الخصم الضريبي",
                p =>
                    (
                        p.Resource == "invoices"
                        || p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    )
                    && p.Action == "view"
            ),
            (
                "REFUND_OFFICER",
                "Refunds & Settlement Specialist",
                "أخصائي التسويات والاستردادات المالية",
                "Processes authorized booking cancellations, deposit releases, and credit adjustments",
                "تنفيذ استرداد مبالغ الحجوزات الملغاة وإرجاع التأمينات وإشعارات الدائن",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
            ),
            (
                "ACCTS_PAYABLE",
                "Accounts Payable & Vendor Accountant",
                "محاسب الموردين والمدفوعات التشغيلية",
                "Reconciles supplier invoices for turf seeds, pool chemicals, and sports equipment",
                "تسوية مستحقات موردي البذور ومواد تعقيم المسابح ومستلزمات الملاعب",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "organization-profiles" && p.Action == "view")
            ),
            (
                "POS_CASHIER",
                "Facility Cashier & Point-of-Sale Clerk",
                "أمين الصندوق ونقاط البيع الميدانية",
                "Collects on-premise court payments, locker rentals, and match day tickets",
                "تحصيل رسوم الملاعب وتأجير الخزائن وتذاكر الدخول الميدانية عبر الكاشير",
                p =>
                    p.Resource == "transactions"
                    || (
                        p.Resource == "reservations"
                        && (p.Action == "view" || p.Action == "checkin")
                    )
            ),
            // Facility Engineering & Maintenance
            (
                "FACILITY_ENG",
                "Head of Facility Engineering",
                "مدير الإدارة الهندسية والمرافق",
                "Maintains sports facilities, HVAC, stadium floodlights, and pumps",
                "صيانة المنشآت الهندسية وأنظمة الإضاءة والمضخات ومكافحة الحريق",
                p =>
                    p.Resource.StartsWith("venue.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "TURF_ENGINEER",
                "Agronomist & Turf Specialist",
                "مهندس المسطحات الخضراء والري",
                "Oversees natural turf aeration, irrigation schedules, and hybrid grass density",
                "متابعة تهوية وتسميد وقص العشب الطبيعي وأنظمة الري الآلي",
                p =>
                    p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "SAFETY_OFFICER",
                "Health, Safety & Security Steward",
                "مسؤول السلامة والصحة والأمن الرياضي",
                "Ensures spectator safety, emergency exits, and crowd management standards",
                "ضمان معايير السلامة العامة ومخارج الطوارئ والتأمين الرياضي",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("safety", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "HVAC_TECH",
                "Aquatic & Mechanical Technician",
                "فني الأنظمة الكهروميكانيكية والمسابح",
                "Maintains pool chlorination, water filtration, and conditioning equipment",
                "صيانة أنظمة فلترة المسابح ومعالجة المياه والتكييف المركزي",
                p =>
                    p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "HEAD_LIFEGUARD",
                "Aquatic Safety & Chief Lifeguard",
                "رئيس المنقذين والسلامة المائية",
                "Monitors pool safety protocols, chemical balance, and swimmer supervision",
                "الإشراف على سلامة السباحين والمضخات ونقاط الإنقاذ السريع",
                p =>
                    (p.Resource == "facilities" || p.Resource == "reservations")
                    && p.Action == "view"
            ),
            (
                "LOCKER_STEWARD",
                "Locker Rooms & Facility Steward",
                "مشرف غرف تبديل الملابس والخزائن",
                "Supervises locker room hygiene, key allocation, and player amenities",
                "الإشراف على نظافة غرف الملابس وتخصيص الخزائن ومستلزمات اللاعبين",
                p =>
                    (p.Resource == "facilities" && p.Action == "view")
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
        ];
}
