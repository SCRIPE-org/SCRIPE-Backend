using Core.Application.Abstractions.Seeding;

namespace PartyKernel.Infrastructure.Providers;

/// <summary>
/// PartyKernel module permission provider.
///
/// Owns all CRUD permissions for Party, PartyPerson, PartyOrganization, PartyRole,
/// PartyRelationship, ContactPoint, and MergeCandidate, and supplies them to the
/// global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: parties, party-people, party-organizations, party-roles,
/// party-relationships, contact-points, merge-candidates
/// </summary>
public sealed class PartyKernelPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "PartyKernel";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Parties ──
            new(
                Resource: "parties",
                Action: "view",
                DescriptionEn: "View the list of Parties and their basic information.",
                DescriptionAr: "عرض قائمة الأطراف ومعلوماتهم الأساسية.",
                NameEn: "View Parties",
                NameAr: "عرض الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "create",
                DescriptionEn: "Create new Parties records.",
                DescriptionAr: "إنشاء سجلات الأطراف جديدة.",
                NameEn: "Create Parties",
                NameAr: "إنشاء الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "update",
                DescriptionEn: "Modify existing Parties details.",
                DescriptionAr: "تعديل تفاصيل الأطراف الحالي.",
                NameEn: "Update Parties",
                NameAr: "تعديل الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "delete",
                DescriptionEn: "Delete a Parties record (soft delete).",
                DescriptionAr: "حذف سجل الأطراف (حذف مؤقت).",
                NameEn: "Delete Parties",
                NameAr: "حذف الأطراف",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // ── Party People ──
            new(
                Resource: "party-people",
                Action: "view",
                DescriptionEn: "View the list of Party People and their basic information.",
                DescriptionAr: "عرض قائمة أطراف الأفراد ومعلوماتهم الأساسية.",
                NameEn: "View Party People",
                NameAr: "عرض أطراف الأفراد",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "create",
                DescriptionEn: "Create new Party People records.",
                DescriptionAr: "إنشاء سجلات أطراف الأفراد جديدة.",
                NameEn: "Create Party People",
                NameAr: "إنشاء أطراف الأفراد",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "update",
                DescriptionEn: "Modify existing Party People details.",
                DescriptionAr: "تعديل تفاصيل أطراف الأفراد الحالي.",
                NameEn: "Update Party People",
                NameAr: "تعديل أطراف الأفراد",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "delete",
                DescriptionEn: "Delete a Party People record (soft delete).",
                DescriptionAr: "حذف سجل أطراف الأفراد (حذف مؤقت).",
                NameEn: "Delete Party People",
                NameAr: "حذف أطراف الأفراد",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // ── Party Organizations ──
            new(
                Resource: "party-organizations",
                Action: "view",
                DescriptionEn: "View the list of Party Organizations and their basic information.",
                DescriptionAr: "عرض قائمة أطراف المؤسسات ومعلوماتهم الأساسية.",
                NameEn: "View Party Organizations",
                NameAr: "عرض أطراف المؤسسات",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "create",
                DescriptionEn: "Create new Party Organizations records.",
                DescriptionAr: "إنشاء سجلات أطراف المؤسسات جديدة.",
                NameEn: "Create Party Organizations",
                NameAr: "إنشاء أطراف المؤسسات",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "update",
                DescriptionEn: "Modify existing Party Organizations details.",
                DescriptionAr: "تعديل تفاصيل أطراف المؤسسات الحالي.",
                NameEn: "Update Party Organizations",
                NameAr: "تعديل أطراف المؤسسات",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "delete",
                DescriptionEn: "Delete a Party Organizations record (soft delete).",
                DescriptionAr: "حذف سجل أطراف المؤسسات (حذف مؤقت).",
                NameEn: "Delete Party Organizations",
                NameAr: "حذف أطراف المؤسسات",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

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
        }.AsReadOnly();
}
