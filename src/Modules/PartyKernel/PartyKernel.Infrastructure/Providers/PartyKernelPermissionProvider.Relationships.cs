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
            // ── Party Roles ──
            new(
                Resource: "party-roles",
                Action: "view",
                DescriptionEn: "View the list of Party Roles and their basic information.",
                DescriptionAr: "عرض قائمة أدوار الأطراف ومعلوماتهم الأساسية.",
                NameEn: "View Party Roles",
                NameAr: "عرض أدوار الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "create",
                DescriptionEn: "Create new Party Roles records.",
                DescriptionAr: "إنشاء سجلات أدوار الأطراف جديدة.",
                NameEn: "Create Party Roles",
                NameAr: "إنشاء أدوار الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "update",
                DescriptionEn: "Modify existing Party Roles details.",
                DescriptionAr: "تعديل تفاصيل أدوار الأطراف الحالي.",
                NameEn: "Update Party Roles",
                NameAr: "تعديل أدوار الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "delete",
                DescriptionEn: "Delete a Party Roles record (soft delete).",
                DescriptionAr: "حذف سجل أدوار الأطراف (حذف مؤقت).",
                NameEn: "Delete Party Roles",
                NameAr: "حذف أدوار الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // ── Party Relationships ──
            new(
                Resource: "party-relationships",
                Action: "view",
                DescriptionEn: "View the list of Party Relationships and their basic information.",
                DescriptionAr: "عرض قائمة علاقات الأطراف ومعلوماتهم الأساسية.",
                NameEn: "View Party Relationships",
                NameAr: "عرض علاقات الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "create",
                DescriptionEn: "Create new Party Relationships records.",
                DescriptionAr: "إنشاء سجلات علاقات الأطراف جديدة.",
                NameEn: "Create Party Relationships",
                NameAr: "إنشاء علاقات الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "update",
                DescriptionEn: "Modify existing Party Relationships details.",
                DescriptionAr: "تعديل تفاصيل علاقات الأطراف الحالي.",
                NameEn: "Update Party Relationships",
                NameAr: "تعديل علاقات الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "delete",
                DescriptionEn: "Delete a Party Relationships record (soft delete).",
                DescriptionAr: "حذف سجل علاقات الأطراف (حذف مؤقت).",
                NameEn: "Delete Party Relationships",
                NameAr: "حذف علاقات الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // ── Contact Points ──
            new(
                Resource: "contact-points",
                Action: "view",
                DescriptionEn: "View the list of Contact Points and their basic information.",
                DescriptionAr: "عرض قائمة نقاط الاتصال ومعلوماتهم الأساسية.",
                NameEn: "View Contact Points",
                NameAr: "عرض نقاط الاتصال",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "create",
                DescriptionEn: "Create new Contact Points records.",
                DescriptionAr: "إنشاء سجلات نقاط الاتصال جديدة.",
                NameEn: "Create Contact Points",
                NameAr: "إنشاء نقاط الاتصال",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "update",
                DescriptionEn: "Modify existing Contact Points details.",
                DescriptionAr: "تعديل تفاصيل نقاط الاتصال الحالي.",
                NameEn: "Update Contact Points",
                NameAr: "تعديل نقاط الاتصال",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "delete",
                DescriptionEn: "Delete a Contact Points record (soft delete).",
                DescriptionAr: "حذف سجل نقاط الاتصال (حذف مؤقت).",
                NameEn: "Delete Contact Points",
                NameAr: "حذف نقاط الاتصال",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // ── Merge Candidates ──
            new(
                Resource: "merge-candidates",
                Action: "view",
                DescriptionEn: "View the list of Merge Candidates and their basic information.",
                DescriptionAr: "عرض قائمة مرشحو الدمج ومعلوماتهم الأساسية.",
                NameEn: "View Merge Candidates",
                NameAr: "عرض مرشحو الدمج",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "create",
                DescriptionEn: "Create new Merge Candidates records.",
                DescriptionAr: "إنشاء سجلات مرشحو الدمج جديدة.",
                NameEn: "Create Merge Candidates",
                NameAr: "إنشاء مرشحو الدمج",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "update",
                DescriptionEn: "Modify existing Merge Candidates details.",
                DescriptionAr: "تعديل تفاصيل مرشحو الدمج الحالي.",
                NameEn: "Update Merge Candidates",
                NameAr: "تعديل مرشحو الدمج",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "delete",
                DescriptionEn: "Delete a Merge Candidates record (soft delete).",
                DescriptionAr: "حذف سجل مرشحو الدمج (حذف مؤقت).",
                NameEn: "Delete Merge Candidates",
                NameAr: "حذف مرشحو الدمج",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            )
        };
}
