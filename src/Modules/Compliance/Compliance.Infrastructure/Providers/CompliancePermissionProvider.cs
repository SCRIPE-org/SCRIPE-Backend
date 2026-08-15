using Core.Application.Abstractions.Seeding;

namespace Compliance.Infrastructure.Providers;

/// <summary>
/// Compliance module permission provider.
///
/// Owns all permissions prefixed with "compliance_" and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// OWNED RESOURCES: compliance_dashboard, compliance_regulations,
///   compliance_consent, compliance_dsr, compliance_retention,
///   compliance_data_inventory, compliance_reports
/// </summary>
public sealed class CompliancePermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Compliance";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Compliance Dashboard ──
            new(
                Resource: "compliance_dashboard",
                Action: "view",
                DescriptionEn: "View the compliance overview dashboard with metrics and status.",
                DescriptionAr: "عرض لوحة الامتثال العامة بمقاييس الحالة.",
                NameEn: "View Compliance Dashboard",
                NameAr: "عرض لوحة الامتثال",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Enabled"
            ),
            new(
                Resource: "compliance_dashboard",
                Action: "export",
                DescriptionEn: "Export compliance data and reports from the dashboard.",
                DescriptionAr: "تصدير بيانات الامتثال والتقارير من لوحة التحكم.",
                NameEn: "Export Compliance Data",
                NameAr: "تصدير بيانات الامتثال",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Reports.Enabled"
            ),

            // ── Regulation Profiles ──
            new(
                Resource: "compliance_regulations",
                Action: "view",
                DescriptionEn: "View regulation profiles (GDPR, CCPA, HIPAA, etc.).",
                DescriptionAr: "عرض ملفات اللوائح (GDPR، CCPA، HIPAA وغيرها).",
                NameEn: "View Regulation Profiles",
                NameAr: "عرض ملفات اللوائح",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Enabled"
            ),
            new(
                Resource: "compliance_regulations",
                Action: "manage",
                DescriptionEn: "Create and manage compliance regulations and consent purposes.",
                DescriptionAr: "إنشاء وإدارة لوائح الامتثال وأغراض الموافقة.",
                NameEn: "Manage Regulations",
                NameAr: "إدارة اللوائح",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Regulations.Enabled"
            ),

            // ── Consent Management ──
            new(
                Resource: "compliance_consent",
                Action: "view",
                DescriptionEn: "View consent records and consent audit history.",
                DescriptionAr: "عرض سجلات الموافقة وسجل التدقيق.",
                NameEn: "View Consent Records",
                NameAr: "عرض سجلات الموافقة",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.ConsentManagement.Enabled"
            ),
            new(
                Resource: "compliance_consent",
                Action: "manage",
                DescriptionEn: "Create and manage consent records and privacy settings.",
                DescriptionAr: "إنشاء وإدارة سجلات الموافقة وإعدادات الخصوصية.",
                NameEn: "Manage Consent",
                NameAr: "إدارة الموافقة",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.ConsentManagement.Enabled"
            ),
            new(
                Resource: "compliance_consent",
                Action: "view_analytics",
                DescriptionEn: "View consent analytics, opt-in rates, and trends.",
                DescriptionAr: "عرض تحليلات الموافقة ومعدلات الاشتراك والاتجاهات.",
                NameEn: "View Consent Analytics",
                NameAr: "عرض تحليلات الموافقة",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.ConsentManagement.Enabled"
            ),

            // ── Data Subject Requests (DSR) ──
            new(
                Resource: "compliance_dsr",
                Action: "view",
                DescriptionEn: "View data subject requests and their current status.",
                DescriptionAr: "عرض طلبات أصحاب البيانات وحالتها الحالية.",
                NameEn: "View Data Subject Requests",
                NameAr: "عرض طلبات أصحاب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),
            new(
                Resource: "compliance_dsr",
                Action: "create",
                DescriptionEn: "Submit new data subject access/erasure/portability requests.",
                DescriptionAr: "تقديم طلبات جديدة للوصول إلى البيانات أو محوها أو نقلها.",
                NameEn: "Submit Data Subject Request",
                NameAr: "تقديم طلب صاحب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),
            new(
                Resource: "compliance_dsr",
                Action: "review",
                DescriptionEn: "Review and approve/reject data subject requests.",
                DescriptionAr: "مراجعة طلبات أصحاب البيانات والموافقة عليها أو رفضها.",
                NameEn: "Review Data Subject Requests",
                NameAr: "مراجعة طلبات أصحاب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),
            new(
                Resource: "compliance_dsr",
                Action: "execute",
                DescriptionEn: "Execute approved DSRs — trigger data erasure or export operations.",
                DescriptionAr: "تنفيذ طلبات DSR المعتمدة — تشغيل عمليات محو البيانات أو تصديرها.",
                NameEn: "Execute Data Subject Request",
                NameAr: "تنفيذ طلب صاحب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),
            new(
                Resource: "compliance_dsr",
                Action: "cancel",
                DescriptionEn: "Cancel pending data subject requests.",
                DescriptionAr: "إلغاء طلبات أصحاب البيانات المعلقة.",
                NameEn: "Cancel Data Subject Request",
                NameAr: "إلغاء طلب صاحب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),
            // NOTE: distinct from "review"/"execute" -- those gate the DSR workflow's own
            // status-transition endpoints. This one exists because Custom Fields' generic
            // value-write gate hard-checks "{permissionResource}.update" for every registered
            // entity type (SaveEntityCustomFieldValuesCommandHandler.cs:63, design doc D5) --
            // without it, custom field values on a DSR record could never be saved by anyone.
            // Does not grant any DSR workflow authority.
            new(
                Resource: "compliance_dsr",
                Action: "update",
                DescriptionEn: "Update custom field values recorded against a data subject request (does not grant review/execute/cancel authority).",
                DescriptionAr: "تحديث قيم الحقول المخصصة المسجلة على طلب صاحب البيانات (لا يمنح صلاحية المراجعة/التنفيذ/الإلغاء).",
                NameEn: "Update DSR Custom Fields",
                NameAr: "تحديث الحقول المخصصة لطلب صاحب البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Dsr.Enabled"
            ),

            // ── Retention Policies ──
            new(
                Resource: "compliance_retention",
                Action: "view",
                DescriptionEn: "View data retention policies and execution history.",
                DescriptionAr: "عرض سياسات الاحتفاظ بالبيانات وسجل التنفيذ.",
                NameEn: "View Retention Policies",
                NameAr: "عرض سياسات الاحتفاظ بالبيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Retention.Enabled"
            ),
            new(
                Resource: "compliance_retention",
                Action: "manage",
                DescriptionEn: "Create and manage data retention policies.",
                DescriptionAr: "إنشاء وإدارة سياسات الاحتفاظ بالبيانات.",
                NameEn: "Manage Retention Policies",
                NameAr: "إدارة سياسات الاحتفاظ بالبيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Retention.Enabled"
            ),
            // Same Custom Fields value-write dependency as compliance_dsr.update above --
            // "manage" already covers create/update/delete of the policy itself, but the
            // generic value-write gate specifically checks "{resource}.update".
            new(
                Resource: "compliance_retention",
                Action: "update",
                DescriptionEn: "Update custom field values recorded against a retention policy (does not grant policy create/delete authority -- use Manage for that).",
                DescriptionAr: "تحديث قيم الحقول المخصصة المسجلة على سياسة الاحتفاظ (لا يمنح صلاحية إنشاء/حذف السياسة، استخدم صلاحية الإدارة لذلك).",
                NameEn: "Update Retention Policy Custom Fields",
                NameAr: "تحديث الحقول المخصصة لسياسة الاحتفاظ",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Retention.Enabled"
            ),

            // ── Data Inventory ──
            new(
                Resource: "compliance_data_inventory",
                Action: "view",
                DescriptionEn: "View data inventory — categories of personal data processed.",
                DescriptionAr: "عرض مخزون البيانات — فئات البيانات الشخصية المعالجة.",
                NameEn: "View Data Inventory",
                NameAr: "عرض مخزون البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.DataInventory.Enabled"
            ),
            new(
                Resource: "compliance_data_inventory",
                Action: "manage",
                DescriptionEn: "Create and manage data inventory categories.",
                DescriptionAr: "إنشاء وإدارة فئات مخزون البيانات.",
                NameEn: "Manage Data Inventory",
                NameAr: "إدارة مخزون البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.DataInventory.Enabled"
            ),
            // Same Custom Fields value-write dependency as compliance_dsr.update /
            // compliance_retention.update above -- "manage" already covers create/update/delete
            // of the inventory item itself, but the generic value-write gate
            // (SaveEntityCustomFieldValuesCommandHandler.cs:63, design doc D5) specifically
            // hard-checks "{permissionResource}.update" for every registered entity type.
            // Without it, custom field values on a data inventory item could never be saved.
            // Does not grant any create/delete authority.
            new(
                Resource: "compliance_data_inventory",
                Action: "update",
                DescriptionEn: "Update custom field values recorded against a data inventory item (does not grant create/delete authority -- use Manage for that).",
                DescriptionAr: "تحديث قيم الحقول المخصصة المسجلة على عنصر مخزون البيانات (لا يمنح صلاحية الإنشاء/الحذف، استخدم صلاحية الإدارة لذلك).",
                NameEn: "Update Data Inventory Custom Fields",
                NameAr: "تحديث الحقول المخصصة لمخزون البيانات",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.DataInventory.Enabled"
            ),

            // ── Compliance Reports ──
            new(
                Resource: "compliance_reports",
                Action: "view",
                DescriptionEn: "View compliance reports, audit exports, and regulatory summaries.",
                DescriptionAr: "عرض تقارير الامتثال وتصدير التدقيق والملخصات التنظيمية.",
                NameEn: "View Compliance Reports",
                NameAr: "عرض تقارير الامتثال",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Reports.Enabled"
            ),
            new(
                Resource: "compliance_reports",
                Action: "generate",
                DescriptionEn: "Generate and download compliance reports on demand.",
                DescriptionAr: "إنشاء وتنزيل تقارير الامتثال عند الطلب.",
                NameEn: "Generate Compliance Reports",
                NameAr: "إنشاء تقارير الامتثال",
                Category: "Compliance",
                RequiredModule: "Compliance",
                RequiredFeature: "Compliance.Reports.Enabled"
            ),
        }.AsReadOnly();
}
