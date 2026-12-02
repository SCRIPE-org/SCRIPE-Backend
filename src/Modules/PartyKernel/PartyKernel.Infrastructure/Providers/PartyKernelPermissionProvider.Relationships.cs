using Core.Application.Abstractions.Seeding;

namespace PartyKernel.Infrastructure.Providers;

/// <summary>
/// Represents the PartyKernelPermissionProvider type.
/// </summary>
public sealed partial class PartyKernelPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Retrieves permission definitions governing party roles, relationships, contact channels, and identity merge candidates.
    /// </summary>
    /// <returns>A collection of permission definitions covering party roles, relationships, contact points, and merge operations.</returns>
    private static IEnumerable<PermissionDefinition> GetRoleAndRelationshipPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Contact Roles (Party Roles) ──
            new(
                Resource: "party-roles",
                Action: "view",
                DescriptionEn: "View business role classifications assigned to contacts.",
                DescriptionAr: "عرض تصنيفات الأدوار المهنية المعينة لجهات الاتصال.",
                NameEn: "View Contact Roles",
                NameAr: "عرض أدوار جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-roles",
                Action: "create",
                DescriptionEn: "Assign business role classifications to contacts.",
                DescriptionAr: "تعيين تصنيفات الأدوار المهنية لجهات الاتصال.",
                NameEn: "Assign Contact Roles",
                NameAr: "تعيين أدوار جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-roles",
                Action: "update",
                DescriptionEn: "Modify existing contact role assignments.",
                DescriptionAr: "تعديل تعيينات أدوار جهات الاتصال الحالية.",
                NameEn: "Update Contact Roles",
                NameAr: "تعديل أدوار جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-roles",
                Action: "delete",
                DescriptionEn: "Remove a contact role classification (soft delete).",
                DescriptionAr: "إزالة تصنيف دور جهة اتصال (حذف مؤقت).",
                NameEn: "Delete Contact Roles",
                NameAr: "حذف أدوار جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Contact Relationships (Party Relationships) ──
            new(
                Resource: "party-relationships",
                Action: "view",
                DescriptionEn: "View relationships between contacts (guardian, emergency contact).",
                DescriptionAr: "عرض العلاقات بين جهات الاتصال (ولي الأمر، جهة اتصال الطوارئ).",
                NameEn: "View Contact Relationships",
                NameAr: "عرض علاقات جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-relationships",
                Action: "create",
                DescriptionEn: "Create new relationships between contacts.",
                DescriptionAr: "إنشاء علاقات جديدة بين جهات الاتصال.",
                NameEn: "Create Contact Relationships",
                NameAr: "إنشاء علاقات جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-relationships",
                Action: "update",
                DescriptionEn: "Modify existing contact relationships.",
                DescriptionAr: "تعديل علاقات جهات الاتصال الحالية.",
                NameEn: "Update Contact Relationships",
                NameAr: "تعديل علاقات جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-relationships",
                Action: "delete",
                DescriptionEn: "Delete a contact relationship record (soft delete).",
                DescriptionAr: "حذف سجل علاقة جهة اتصال (حذف مؤقت).",
                NameEn: "Delete Contact Relationships",
                NameAr: "حذف علاقات جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Contact Methods (Contact Points) ──
            new(
                Resource: "contact-points",
                Action: "view",
                DescriptionEn: "View authorized phone numbers and email addresses for contacts.",
                DescriptionAr: "عرض أرقام الهواتف وعناوين البريد الإلكتروني المصرح بها لجهات الاتصال.",
                NameEn: "View Contact Methods",
                NameAr: "عرض وسائل الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "contact-points",
                Action: "create",
                DescriptionEn: "Add new phone numbers and email addresses to contacts.",
                DescriptionAr: "إضافة أرقام هواتف وعناوين بريد إلكتروني جديدة لجهات الاتصال.",
                NameEn: "Create Contact Methods",
                NameAr: "إضافة وسائل الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "contact-points",
                Action: "update",
                DescriptionEn: "Modify existing contact phone numbers and email addresses.",
                DescriptionAr: "تعديل أرقام الهواتف وعناوين البريد الإلكتروني الحالية لجهات الاتصال.",
                NameEn: "Update Contact Methods",
                NameAr: "تعديل وسائل الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "contact-points",
                Action: "delete",
                DescriptionEn: "Delete a contact phone number or email address (soft delete).",
                DescriptionAr: "حذف رقم هاتف أو بريد إلكتروني لجهة اتصال (حذف مؤقت).",
                NameEn: "Delete Contact Methods",
                NameAr: "حذف وسائل الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Duplicate Review Candidates (Merge Candidates) ──
            new(
                Resource: "merge-candidates",
                Action: "view",
                DescriptionEn: "View potential duplicate contact candidates.",
                DescriptionAr: "عرض مرشحي جهات الاتصال المكررة المحتملة.",
                NameEn: "View Duplicate Candidates",
                NameAr: "عرض مرشحي التكرار",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "merge-candidates",
                Action: "create",
                DescriptionEn: "Flag potential duplicate contact candidates.",
                DescriptionAr: "تحديد مرشحي جهات الاتصال المكررة المحتملة.",
                NameEn: "Create Duplicate Candidates",
                NameAr: "إنشاء مرشحي التكرار",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "merge-candidates",
                Action: "update",
                DescriptionEn: "Review and update duplicate contact candidate status.",
                DescriptionAr: "مراجعة وتحديث حالة مرشحي جهات الاتصال المكررة.",
                NameEn: "Update Duplicate Candidates",
                NameAr: "تحديث مرشحي التكرار",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "merge-candidates",
                Action: "delete",
                DescriptionEn: "Delete a duplicate contact candidate record (soft delete).",
                DescriptionAr: "حذف سجل مرشح تكرار جهة اتصال (حذف مؤقت).",
                NameEn: "Delete Duplicate Candidates",
                NameAr: "حذف مرشحي التكرار",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Contact Points Data Exchange (.import / .export) ──
            new(
                Resource: "contact-points",
                Action: "import",
                DescriptionEn: "Bulk import phone and email contact methods via Data Exchange Studio.",
                DescriptionAr: "استيراد وسائل الاتصال بشكل جماعي عبر استوديو تبادل البيانات.",
                NameEn: "Import Contact Methods",
                NameAr: "استيراد وسائل الاتصال",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.DataImport"
            ),
            new(
                Resource: "contact-points",
                Action: "export",
                DescriptionEn: "Export phone and email contact methods via Data Exchange Studio.",
                DescriptionAr: "تصدير وسائل الاتصال عبر استوديو تبادل البيانات.",
                NameEn: "Export Contact Methods",
                NameAr: "تصدير وسائل الاتصال",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
        };
}
