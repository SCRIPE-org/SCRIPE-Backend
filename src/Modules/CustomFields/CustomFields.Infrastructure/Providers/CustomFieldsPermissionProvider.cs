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
                RequiredModule: "CustomFields"
            ),
            new(
                Resource: "custom-fields",
                Action: "create",
                DescriptionEn: "Create new customField records.",
                DescriptionAr: "إنشاء سجلات CustomField جديدة.",
                NameEn: "Create CustomField",
                NameAr: "إنشاء CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields"
            ),
            new(
                Resource: "custom-fields",
                Action: "update",
                DescriptionEn: "Modify existing customField details.",
                DescriptionAr: "تعديل تفاصيل CustomField الحالي.",
                NameEn: "Update CustomField",
                NameAr: "تعديل CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields"
            ),
            new(
                Resource: "custom-fields",
                Action: "delete",
                DescriptionEn: "Delete a customField record (soft delete).",
                DescriptionAr: "حذف سجل CustomField (حذف مؤقت).",
                NameEn: "Delete CustomField",
                NameAr: "حذف CustomField",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields"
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
                PlatformOnly: true
            ),
        }.AsReadOnly();
}
