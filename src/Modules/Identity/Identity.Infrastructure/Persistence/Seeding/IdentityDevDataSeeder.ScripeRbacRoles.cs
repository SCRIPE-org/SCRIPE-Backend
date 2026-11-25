using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Authoritative 16-role RBAC matrix catalog and permission synchronization helpers for the
/// sovereign <c>SCRIPE</c> internal tenant under <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record ScripeRoleMatrixSpec(
        string Code,
        int Priority,
        string NameEn,
        string NameAr,
        string DescriptionEn,
        string DescriptionAr,
        bool IsSystem,
        bool IsDefaultRole,
        string DefaultLandingTarget,
        bool IsLandingEnforced,
        Guid? DeterministicRoleId,
        Dictionary<string, (string Scope, string FlsJson)> Permissions
    );

    private static bool IsScripeInternalEligiblePermission(Permission permission) =>
        !permission.PlatformOnly
        && !permission.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(permission.RequiredModule, "Plugins", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(
            permission.RequiredModule,
            "Marketplace",
            StringComparison.OrdinalIgnoreCase
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildRolePermissionMap(
        string defaultScope,
        string spaceSeparatedCodes,
        params (string Scope, string FlsJson, string Codes)[] overrides
    )
    {
        var map = new Dictionary<string, (string Scope, string FlsJson)>(
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var token in ParseCodeTokens(spaceSeparatedCodes))
        {
            map[token] = (defaultScope, "[]");
        }

        foreach (var (scope, flsJson, overrideCodes) in overrides)
        {
            foreach (var token in ParseCodeTokens(overrideCodes))
            {
                map[token] = (scope, flsJson);
            }
        }

        return map;
    }

    private static string[] ParseCodeTokens(string spaceSeparatedCodes) =>
        spaceSeparatedCodes.Split(
            [' ', '\r', '\n', '\t'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

    private static IReadOnlyList<ScripeRoleMatrixSpec> GetScripeRbacRoleSpecs(
        Guid scripeTenantId
    ) =>
        [
            new(
                "T_SCRIPE_EXEC_LEAD",
                10,
                "Executive Leadership & Strategy",
                "القيادة التنفيذية والاستراتيجية",
                "Cross-workspace executive oversight, analytics, and sponsorship board approvals",
                "إشراف تنفيذي عبر مساحات العمل وتحليلات واعتمادات لجنة الرعايات",
                false,
                false,
                "hub",
                false,
                null,
                BuildExecLeadPermissions()
            ),
            new(
                "T_SCRIPE_IT_SEC",
                20,
                "IT & Identity Security Admin",
                "مدير تقنية المعلومات وأمن الهوية",
                "Tenant identity, roles, user groups, security policy, SSO, and integration ops",
                "إدارة الهوية والأدوار ومجموعات المستخدمين والأمان والتسجيل الموحد والتكاملات",
                false,
                false,
                "workspace:admin",
                true,
                null,
                BuildItSecPermissions()
            ),
            new(
                "T_SCRIPE_COMPLIANCE_DPO",
                30,
                "Compliance & Data Protection Officer",
                "مسؤول الامتثال وحماية البيانات",
                "Privacy governance, PDPL/GDPR DSR execution, legal review, and audit exports",
                "حوكمة الخصوصية وطلبات أصحاب البيانات والمراجعة القانونية وتصدير التدقيق",
                false,
                false,
                "workspace:compliance",
                true,
                null,
                BuildComplianceDpoPermissions()
            ),
            new(
                "T_SCRIPE_DATA_INT",
                35,
                "Data Engineering & Integrations Lead",
                "قائد هندسة البيانات والتكاملات",
                "Data Exchange Studio migrations, custom fields, master party data, and webhooks",
                "ترحيل البيانات والحقول المخصصة وبيانات الأطراف الرئيسية وربط الويب هوك",
                false,
                false,
                "menu:data-transfer-entities",
                false,
                null,
                BuildDataIntPermissions()
            ),
            new(
                "T_SCRIPE_CRM_MANAGER",
                40,
                "SCRIPE Commercial Director",
                "المدير التجاري لشركة سكرايب",
                "Manages SCRIPE B2B sales pipelines, enterprise deals, and stage approvals",
                "إدارة خطوط المبيعات المؤسسية والصفقات واعتمادات المراحل في سكرايب",
                false,
                false,
                "workspace:crm",
                true,
                DevSeedConstants.GetScripeCrmManagerRoleId(scripeTenantId),
                BuildCrmManagerPermissions()
            ),
            new(
                "T_SCRIPE_FIN_CTRL",
                42,
                "Finance Controller",
                "المراقب المالي",
                "Receivables, refund approvals, pricing governance, and Tier-2 billing operations",
                "المستحقات واعتمادات الاسترداد وحوكمة التسعير وعمليات الفوترة الداخلية",
                false,
                false,
                "menu:venue-money",
                true,
                null,
                BuildFinCtrlPermissions()
            ),
            new(
                "T_SCRIPE_HR_MGR",
                45,
                "HR & People Operations Manager",
                "مدير الموارد البشرية وشؤون الكوادر",
                "Staff lifecycle, employment records, competencies, and organization structure",
                "إدارة دورة حياة الكوادر وسجلات التوظيف والكفاءات والهيكل التنظيمي",
                false,
                false,
                "workspace:hrms",
                true,
                null,
                BuildHrMgrPermissions()
            ),
            new(
                "T_SCRIPE_VENUE_OPS",
                50,
                "Venue Operations Manager",
                "مدير تشغيل الملاعب والمنشآت",
                "Manages demo arena facilities, schedules, bookings, and venue scope overrides",
                "إدارة مرافق ساحة العرض والجداول والحجوزات وتجاوز نطاق تشغيل المنشآت",
                false,
                false,
                "workspace:venue",
                true,
                DevSeedConstants.GetScripeVenueOpsRoleId(scripeTenantId),
                BuildVenueOpsPermissions()
            ),
            new(
                "T_SCRIPE_CRM_SALES_REP",
                60,
                "Enterprise Account Executive",
                "تنفيذي حسابات المؤسسات",
                "Qualifies club leads and progresses commercial opportunities within owned scope",
                "تأهيل العملاء المحتملين ومتابعة الفرص البيعية ضمن النطاق المملوك",
                false,
                false,
                "workspace:crm",
                true,
                DevSeedConstants.GetScripeCrmSalesRepRoleId(scripeTenantId),
                BuildCrmSalesRepPermissions()
            ),
            new(
                "T_SCRIPE_FIN_ACCT",
                65,
                "Staff Accountant",
                "محاسب مالي",
                "Records payments, receipts, and receivables without refund approval authority",
                "تسجيل المدفوعات والإيصالات والمستحقات دون صلاحية اعتماد الاسترداد",
                false,
                false,
                "menu:venue-payments",
                true,
                null,
                BuildFinAcctPermissions()
            ),
            new(
                "T_SCRIPE_HR_COORD",
                75,
                "HR Coordinator",
                "منسق الموارد البشرية",
                "Supports staff directory, onboarding, scheduling, and competency records",
                "دعم دليل الكوادر والتعيينات وجداول التوافر وسجلات الكفاءات",
                false,
                false,
                "workspace:hrms",
                true,
                null,
                BuildHrCoordPermissions()
            ),
            new(
                "T_SCRIPE_VENUE_COORD",
                78,
                "Venue Arena Coordinator",
                "منسق حجوزات الساحة",
                "Operates assigned showcase courts, reservations, and check-in workflows",
                "تشغيل الملاعب المخصصة والحجوزات وإجراءات تسجيل الحضور",
                false,
                false,
                "workspace:venue",
                true,
                null,
                BuildVenueCoordPermissions()
            ),
            new(
                "T_SCRIPE_CRM_SDR",
                80,
                "Sales Development Representative",
                "مندوب تطوير المبيعات",
                "Top-of-funnel lead capture, outreach activities, and read-only deal tracking",
                "تأهيل العملاء المحتملين المبدئي وأنشطة التواصل ومتابعة الفرص للقراءة فقط",
                false,
                false,
                "menu:crm-leads",
                true,
                null,
                BuildCrmSdrPermissions()
            ),
            new(
                "T_SCRIPE_AUDITOR",
                85,
                "Internal Read-Only Auditor",
                "المدقق الداخلي (قراءة فقط)",
                "Independent tenant-wide read-only audit, compliance, and operational assurance",
                "تدقيق ومراجعة مستقلة للقراءة فقط عبر السجلات والامتثال والعمليات",
                false,
                false,
                "menu:audit",
                true,
                null,
                BuildAuditorPermissions()
            ),
            new(
                "T_SCRIPE_EMPLOYEE",
                900,
                "Internal Employee Baseline",
                "الموظف الداخلي الأساسي",
                "Default baseline self-service role automatically assigned to internal staff",
                "الدور الافتراضي للخدمة الذاتية الممنوح تلقائياً لموظفي سكرايب",
                true,
                true,
                "hub",
                false,
                null,
                BuildEmployeePermissions()
            ),
        ];
}
