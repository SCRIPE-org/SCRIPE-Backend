using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// Permission catalog for P-4 shared option sets.
///
/// <para>
/// A second <see cref="IModulePermissionProvider"/> for the CustomFields module rather than more
/// entries in <see cref="CustomFieldsPermissionProvider"/>. <c>PermissionSeeder.SyncFromProvidersAsync</c>
/// flattens every registered provider and keys each definition on <c>Resource + Action</c>, so
/// multiple providers per module are supported and produce exactly the same seeded rows. Keeping
/// these here means the option-set work adds a file instead of editing one that other work in this
/// module is concurrently changing.
/// </para>
///
/// <para>
/// OWNED RESOURCES: <c>custom-field-option-sets</c>
/// </para>
/// </summary>
public sealed class CustomFieldOptionSetsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "CustomFields";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "custom-field-option-sets",
                Action: "view",
                DescriptionEn: "View shared option sets -- the reusable option lists that many Select and MultiSelect fields can share -- and their versions.",
                DescriptionAr: "عرض مجموعات الخيارات المشتركة -- قوائم الخيارات القابلة لإعادة الاستخدام التي يمكن أن تشترك فيها حقول الاختيار -- وإصداراتها.",
                NameEn: "View Option Sets",
                NameAr: "عرض مجموعات الخيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-option-sets",
                Action: "create",
                DescriptionEn: "Create shared option sets and add new draft versions to them.",
                DescriptionAr: "إنشاء مجموعات خيارات مشتركة وإضافة إصدارات مسودة جديدة إليها.",
                NameEn: "Create Option Set",
                NameAr: "إنشاء مجموعة خيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-option-sets",
                Action: "update",
                DescriptionEn: "Edit a shared option set's details and the contents of its draft versions. Platform-maintained sets are never editable, whatever permissions the caller holds.",
                DescriptionAr: "تعديل تفاصيل مجموعة الخيارات المشتركة ومحتويات إصداراتها المسودة. المجموعات التي تديرها المنصة غير قابلة للتعديل مهما كانت صلاحيات المستخدم.",
                NameEn: "Update Option Set",
                NameAr: "تعديل مجموعة الخيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-option-sets",
                Action: "delete",
                DescriptionEn: "Delete a shared option set (soft delete). Refused while any field is still bound to one of its versions.",
                DescriptionAr: "حذف مجموعة خيارات مشتركة (حذف مؤقت). يُرفض الحذف طالما بقي أي حقل مرتبطاً بأحد إصداراتها.",
                NameEn: "Delete Option Set",
                NameAr: "حذف مجموعة الخيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-option-sets",
                Action: "publish",
                DescriptionEn: "Publish a draft option-set version, making it the one version new bindings resolve to. Fields already bound to an earlier version are not moved.",
                DescriptionAr: "نشر إصدار مسودة من مجموعة الخيارات ليصبح الإصدار الذي ترتبط به الحقول الجديدة. لا تُنقل الحقول المرتبطة بإصدار سابق.",
                NameEn: "Publish Option Set Version",
                NameAr: "نشر إصدار مجموعة الخيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
            new(
                Resource: "custom-field-option-sets",
                Action: "bind",
                DescriptionEn: "Bind, rebind or unbind a custom field to a shared option set. Rebinding can deactivate options a field is currently offering, so it is a separate permission from editing the set itself.",
                DescriptionAr: "ربط حقل مخصص بمجموعة خيارات مشتركة أو إعادة ربطه أو فك ارتباطه. قد تؤدي إعادة الربط إلى إيقاف خيارات يعرضها الحقل حالياً، لذلك فهي صلاحية منفصلة عن تعديل المجموعة نفسها.",
                NameEn: "Bind Field To Option Set",
                NameAr: "ربط حقل بمجموعة خيارات",
                Category: "CustomFields Management",
                RequiredModule: "CustomFields",
                RequiredFeature: "CustomFields.Enabled"
            ),
        }.AsReadOnly();
}
