namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Canonical 10-UserGroup catalog and <c>GRP_SCRIPE_PII_MASKED</c> dotted-resource
/// field-restriction overlays for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record ScripeUserGroupSpec(
        string Code,
        string NameEn,
        string NameAr,
        string DescriptionEn,
        string DescriptionAr,
        string? PrimaryRoleCode
    );

    private static readonly IReadOnlyList<ScripeUserGroupSpec> ScripeUserGroupSpecs =
    [
        new(
            "GRP_SCRIPE_EXEC",
            "SCRIPE Executive Steering",
            "اللجنة التنفيذية - سكرايب",
            "Cross-workspace strategic governance & sponsorship board oversight",
            "حوكمة استراتيجية عبر مساحات العمل وإشراف لجنة الرعايات التنفيذية",
            "T_SCRIPE_EXEC_LEAD"
        ),
        new(
            "GRP_SCRIPE_IT_SEC",
            "SCRIPE Platform & Identity Security",
            "فريق التقنية وأمن الهوية - سكرايب",
            "Identity, SSO, OAuth, API keys, webhooks & security console",
            "الهوية والتسجيل الموحد ومفاتيح الربط ووحدة التحكم الأمنية",
            "T_SCRIPE_IT_SEC"
        ),
        new(
            "GRP_SCRIPE_COMPLIANCE",
            "SCRIPE Privacy, Legal & DPO",
            "فريق الامتثال وحماية البيانات - سكرايب",
            "PDPL/GDPR DSR execution, consent management, audit exports",
            "تنفيذ طلبات الخصوصية وإدارة الموافقات وتصدير سجلات التدقيق",
            "T_SCRIPE_COMPLIANCE_DPO"
        ),
        new(
            "GRP_SCRIPE_DATA_INT",
            "SCRIPE Data Engineering & Integrations",
            "فريق البيانات والتكامل - سكرايب",
            "Data Exchange Studio multi-sheet DAG migrations & CustomFields",
            "استوديو تبادل البيانات وترحيل الكيانات والحقول المخصصة",
            "T_SCRIPE_DATA_INT"
        ),
        new(
            "GRP_SCRIPE_SALES",
            "SCRIPE Commercial Revenue Team",
            "فريق الإيرادات والمبيعات المؤسسية - سكرايب",
            "Preserved seeded sales team managing EGP B2B pipelines",
            "فريق المبيعات المؤسسية المسؤول عن الصفقات والشراكات بالجنيه المصري",
            "T_SCRIPE_CRM_SALES_REP"
        ),
        new(
            "GRP_SCRIPE_DEMO",
            "SCRIPE Solutions & Demo Arena Ops",
            "فريق الحلول وتشغيل ساحة العرض - سكرايب",
            "Preserved seeded demo arena operators running live club showcases",
            "فريق تشغيل ساحة العرض التجريبية والعروض الحية للأندية",
            "T_SCRIPE_VENUE_COORD"
        ),
        new(
            "GRP_SCRIPE_HR",
            "SCRIPE People & HR Operations",
            "فريق الموارد البشرية - سكرايب",
            "Staff onboarding, competencies, organization structure & tasks",
            "تعيين الكوادر وسجلات التوظيف والكفاءات والهيكل التنظيمي",
            "T_SCRIPE_HR_COORD"
        ),
        new(
            "GRP_SCRIPE_FINANCE",
            "SCRIPE Finance & Billing Operations",
            "فريق المالية والفوترة - سكرايب",
            "Receivables, payments, pricing catalog & Tier-2 subscription gateways",
            "المستحقات والمدفوعات والتسعير وبوابات الفوترة الداخلية",
            "T_SCRIPE_FIN_ACCT"
        ),
        new(
            "GRP_SCRIPE_AUDIT_READ",
            "SCRIPE Internal Audit & Assurance",
            "فريق التدقيق الداخلي - سكرايب",
            "Independent read-only assurance across Audit, Compliance & Ops",
            "ضمان ومراجعة مستقلة للقراءة فقط عبر التدقيق والامتثال والعمليات",
            "T_SCRIPE_AUDITOR"
        ),
        new(
            "GRP_SCRIPE_PII_MASKED",
            "SCRIPE PII & Commercial Masking Overlay",
            "طبقة حجب البيانات الحساسة - سكرايب",
            "Additive security cap unioned on top of any role combination via UserGroupRestriction",
            "طبقة حجب إضافية تفرض إخفاء الحقول الحساسة والتجارية فوق أي دور",
            null
        ),
    ];

    private static readonly IReadOnlyDictionary<string, string> ScripePiiMaskedRestrictions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["crm.opportunities"] =
                "[\"estimatedAmount\",\"directCreateRationale\",\"closeNotes\",\"approvalEvidenceRef\"]",
            ["employment-records"] = "[\"startDate\",\"endDate\",\"employmentType\"]",
            ["finance.payments"] =
                "[\"amount\",\"allocatedAmount\",\"unallocatedAmount\",\"externalReference\"]",
            ["parties"] = "[\"linkedAdminId\",\"linkedCustomerAccountId\"]",
            ["admins"] = "[\"phoneNumber\",\"email\",\"notes\",\"lastLoginAt\"]",
        };
}
