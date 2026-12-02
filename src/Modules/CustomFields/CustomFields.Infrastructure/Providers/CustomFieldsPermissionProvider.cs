using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module permission provider.
///
/// Owns all CRUD permissions for CustomFields and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: custom-fields
/// </summary>
public sealed class CustomFieldsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "CustomFields";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── CustomField Management ──
            new(
                Resource: "custom-fields",
                Action: "view",
                DescriptionEn: "View the list of customFields and their basic information.",
                DescriptionAr: "عرض قائمة CustomFields ومعلوماتهم الأساسية.",
                NameEn: "View CustomFields",
                NameAr: "عرض CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "create",
                DescriptionEn: "Create new customField records.",
                DescriptionAr: "إنشاء سجلات CustomField جديدة.",
                NameEn: "Create CustomField",
                NameAr: "إنشاء CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "update",
                DescriptionEn: "Modify existing customField details.",
                DescriptionAr: "تعديل تفاصيل CustomField الحالي.",
                NameEn: "Update CustomField",
                NameAr: "تعديل CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "delete",
                DescriptionEn: "Delete a customField record (soft delete).",
                DescriptionAr: "حذف سجل CustomField (حذف مؤقت).",
                NameEn: "Delete CustomField",
                NameAr: "حذف CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "backfill",
                DescriptionEn: "Run one-shot data-migration operations for CustomFields (e.g. the Wave 1 Step 1.2 definitions backfill). SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل عمليات ترحيل بيانات لمرة واحدة لـ CustomFields (مثل ترحيل تعريفات الموجة 1 الخطوة 1.2). للمشرف الخارق فقط، ويُعاد التحقق من ذلك من جهة الخادم بغض النظر عن هذا الإذن.",
                NameEn: "Backfill CustomFields",
                NameAr: "ترحيل بيانات CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "backfill-values",
                DescriptionEn: "Run the one-shot historical value backfill for CustomFields (Wave 1 Step 1.3). SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل ترحيل بيانات القيم التاريخية لمرة واحدة لـ CustomFields (الموجة 1 الخطوة 1.3). للمشرف الخارق فقط، ويُعاد التحقق من ذلك من جهة الخادم.",
                NameEn: "Backfill CustomFields Values",
                NameAr: "ترحيل قيم CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "reconcile-values",
                DescriptionEn: "View the Wave 1 Step 1.3 reconciliation report comparing CustomFieldValue and EntityFieldValue. SuperAdmin-only.",
                DescriptionAr: "عرض تقرير تسوية الموجة 1 الخطوة 1.3 الذي يقارن CustomFieldValue و EntityFieldValue. للمشرف الخارق فقط.",
                NameEn: "View CustomFields Reconciliation Report",
                NameAr: "عرض تقرير تسوية CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "sweep-orphaned-twins",
                DescriptionEn: "Run the one-shot orphan-twin sweep for CustomFields (Wave 1 Step 1.5 Part A, D28) -- soft-deletes FieldDefinition twins whose source CustomField was deleted before Step 1.4's delete-twin dual-write shipped. SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل عملية تنظيف السجلات اليتيمة لمرة واحدة لـ CustomFields (الموجة 1 الخطوة 1.5 الجزء أ، D28) -- تحذف بشكل مؤقت نسخ FieldDefinition التي حُذف مصدرها CustomField قبل إطلاق الكتابة المزدوجة لحذف النسخة في الخطوة 1.4. للمشرف الخارق فقط، ويُعاد التحقق من ذلك من جهة الخادم.",
                NameEn: "Sweep Orphaned CustomFields Twins",
                NameAr: "تنظيف نسخ CustomFields اليتيمة",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "repair-twins",
                DescriptionEn: "Run the one-shot existing-twin repair-sync for CustomFields (Wave 1 Step 1.5 Part A, D27(d)) -- re-mirrors every FieldDefinition/FieldVersion/FieldOption twin against its live CustomField source's current state. SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل عملية إعادة مزامنة النسخ الحالية لمرة واحدة لـ CustomFields (الموجة 1 الخطوة 1.5 الجزء أ، D27(d)) -- تعيد مزامنة كل نسخة FieldDefinition/FieldVersion/FieldOption مع الحالة الحالية لمصدرها CustomField. للمشرف الخارق فقط، ويُعاد التحقق من ذلك من جهة الخادم.",
                NameEn: "Repair CustomFields Twins",
                NameAr: "إصلاح نسخ CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "move-date-values",
                DescriptionEn: "Run the one-shot, re-runnable Date value data move for CustomFields (Wave 3.1 Task 6) -- converts existing Date rows' UTC-timestamp residue into a true calendar date on both CustomFieldValue and EntityFieldValue. SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل عملية نقل بيانات قيم التاريخ القابلة لإعادة التشغيل لـ CustomFields (الموجة 3.1 المهمة 6) -- تحوّل بقايا الطابع الزمني UTC في سجلات Date الحالية إلى تاريخ تقويمي حقيقي على كل من CustomFieldValue و EntityFieldValue. للمشرف الخارق فقط، ويُعاد التحقق من ذلك من جهة الخادم.",
                NameEn: "Move CustomFields Date Values",
                NameAr: "نقل قيم التاريخ في CustomFields",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            new(
                Resource: "custom-fields",
                Action: "view-history",
                DescriptionEn: "View a custom field's change history -- who created, edited, deactivated or deleted the definition and its options. Scoped: the tenants whose changes are visible follow this permission's own data scope. Platform-owned fields are Super Admin only.",
                DescriptionAr: "عرض سجل تغييرات الحقل المخصص -- من أنشأ التعريف وخياراته أو عدّلها أو أوقفها أو حذفها. مُحدَّد النطاق: تتبع المؤسسات التي تظهر تغييراتها نطاق بيانات هذا الإذن. الحقول المملوكة للمنصة متاحة لمشرف المنصة الخارق فقط.",
                NameEn: "View CustomField History",
                NameAr: "عرض سجل تغييرات الحقل المخصص",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "view-sensitive",
                DescriptionEn: "View and reveal unmasked values of sensitive and confidential custom fields with audit logging.",
                DescriptionAr: "عرض وكشف القيم غير المحجوبة للحقول المخصصة الحساسة والسرية مع تسجيل التدقيق.",
                NameEn: "View Sensitive CustomField Values",
                NameAr: "عرض قيم الحقول المخصصة الحساسة",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "manage-keys",
                DescriptionEn: "Manage tenant encryption keys, trigger rewrap migrations, and inspect cryptographic audit logs.",
                DescriptionAr: "إدارة مفاتيح تشفير المؤسسة وبدء عمليات إعادة التغليف وتدقيق سجلات التشفير.",
                NameEn: "Manage CustomField Encryption Keys",
                NameAr: "إدارة مفاتيح تشفير الحقول المخصصة",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "view-usage",
                DescriptionEn: "View how much data a custom field is carrying and what deleting it would cost -- value counts per record type, option count, and which other fields' visibility depends on it. For a platform-owned field, only a platform Super Admin sees the cross-organisation totals.",
                DescriptionAr: "عرض حجم البيانات التي يحملها الحقل المخصص وتكلفة حذفه -- عدد القيم لكل نوع سجل، وعدد الخيارات، والحقول الأخرى التي يعتمد ظهورها عليه. للحقول المملوكة للمنصة، لا يرى الإجماليات عبر المؤسسات إلا مشرف المنصة الخارق.",
                NameEn: "View CustomField Usage",
                NameAr: "عرض استخدام الحقل المخصص",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "export",
                DescriptionEn: "Export custom-field DEFINITIONS as a spreadsheet -- what fields exist, of what type, with what configuration. Does not include stored values. Fields the caller is restricted from seeing are omitted from the file.",
                DescriptionAr: "تصدير تعريفات الحقول المخصصة كملف Excel -- ما هي الحقول الموجودة وأنواعها وإعداداتها. لا يشمل القيم المخزّنة. الحقول المقيّدة للمتصل مُستبعدة من الملف.",
                NameEn: "Export CustomField Definitions",
                NameAr: "تصدير تعريفات الحقول المخصصة",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-fields",
                Action: "backfill-field-group-keys",
                DescriptionEn: "Run the one-shot backfill that gives every field group a stable machine key (Wave 6 row 6.5). Must run before the migration that adds the unique index. SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "تشغيل ترحيل لمرة واحدة يمنح كل مجموعة حقول مفتاحاً ثابتاً (الموجة 6 الصف 6.5). للمشرف الخارق فقط، ويُعاد التحقق من جهة الخادم.",
                NameEn: "Backfill Field Group Keys",
                NameAr: "ترحيل مفاتيح مجموعات الحقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            // The field-version lifecycle (P-10): mint a draft of a definition's live schema, then
            // publish it. ONE permission covering both halves, not two -- a draft exists only to be
            // published and a publish needs a draft, so "may draft but not publish" and its inverse
            // are grants with no meaning. Deliberately NOT a reuse of custom-fields.update: that is
            // tenant-grantable and held by any admin who renames a label, while publishing a version
            // republishes a schema across every tenant and can turn off visibility-rule enforcement
            // for all of them. PlatformOnly for the same reason the ops permissions are -- both
            // handlers require a true Super Admin and re-check it themselves, and PlatformOnly is what
            // stops the attribute from being the more permissive of the two (it is refused at grant
            // time for a tenant-scoped role, and refused again at request time for any caller carrying
            // a tenantId claim).
            new(
                Resource: "custom-fields",
                Action: "publish",
                DescriptionEn: "Manage a custom field's schema versions: create a draft copy of the currently published version, and publish that draft (deprecating the version it supersedes). Refuses any publish that would drop visibility-rule enforcement. SuperAdmin-only; re-checked server-side regardless of this permission.",
                DescriptionAr: "إدارة إصدارات مخطط الحقل المخصص: إنشاء نسخة مسودة من الإصدار المنشور حالياً، ونشر تلك المسودة (مع إيقاف الإصدار الذي تحل مكانه). يُرفض أي نشر يؤدي إلى إلغاء تطبيق قواعد الإظهار. للمشرف الخارق فقط، ويُعاد التحقق من جهة الخادم بغض النظر عن هذا الإذن.",
                NameEn: "Publish CustomField Versions",
                NameAr: "نشر إصدارات الحقل المخصص",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled",
                PlatformOnly: true
            ),
            // ── Field Group Management (Wave 5 row 5.2) ──
            new(
                Resource: "custom-field-groups",
                Action: "view",
                DescriptionEn: "View the list of field groups and their basic information.",
                DescriptionAr: "عرض قائمة مجموعات الحقول ومعلوماتها الأساسية.",
                NameEn: "View Field Groups",
                NameAr: "عرض مجموعات الحقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-groups",
                Action: "create",
                DescriptionEn: "Create new field groups.",
                DescriptionAr: "إنشاء مجموعات حقول جديدة.",
                NameEn: "Create Field Group",
                NameAr: "إنشاء مجموعة حقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-groups",
                Action: "update",
                DescriptionEn: "Modify existing field group details.",
                DescriptionAr: "تعديل تفاصيل مجموعة الحقول الحالية.",
                NameEn: "Update Field Group",
                NameAr: "تعديل مجموعة الحقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-groups",
                Action: "delete",
                DescriptionEn: "Delete a field group (soft delete). Fields in the group are ungrouped, never blocked or cascade-deleted.",
                DescriptionAr: "حذف مجموعة حقول (حذف مؤقت). تصبح الحقول في المجموعة بلا مجموعة، دون حظر أو حذف تسلسلي.",
                NameEn: "Delete Field Group",
                NameAr: "حذف مجموعة الحقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-groups",
                Action: "reorder",
                DescriptionEn: "Reorder field groups within an entity type.",
                DescriptionAr: "إعادة ترتيب مجموعات الحقول ضمن نوع الكيان.",
                NameEn: "Reorder Field Groups",
                NameAr: "إعادة ترتيب مجموعات الحقول",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            // -- Field Visibility Rules (Wave 5 row 5.3) --
            new(
                Resource: "custom-field-visibility-rules",
                Action: "view",
                DescriptionEn: "View the visibility rules configured on custom fields.",
                DescriptionAr: "عرض قواعد الإظهار المهيأة على الحقول المخصصة.",
                NameEn: "View Visibility Rules",
                NameAr: "عرض قواعد الإظهار",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-visibility-rules",
                Action: "create",
                DescriptionEn: "Create visibility rules that hide a custom field on records where it does not apply.",
                DescriptionAr: "إنشاء قواعد إظهار تخفي حقلاً مخصصاً على السجلات التي لا ينطبق عليها.",
                NameEn: "Create Visibility Rule",
                NameAr: "إنشاء قاعدة إظهار",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-visibility-rules",
                Action: "update",
                DescriptionEn: "Modify existing visibility rules.",
                DescriptionAr: "تعديل قواعد الإظهار الحالية.",
                NameEn: "Update Visibility Rule",
                NameAr: "تعديل قاعدة الإظهار",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-visibility-rules",
                Action: "delete",
                DescriptionEn: "Delete visibility rules, making the field unconditionally visible again.",
                DescriptionAr: "حذف قواعد الإظهار، مما يجعل الحقل مرئياً دون شروط.",
                NameEn: "Delete Visibility Rule",
                NameAr: "حذف قاعدة الإظهار",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
        }.AsReadOnly();
}
