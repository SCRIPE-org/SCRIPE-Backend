using Core.Application.Abstractions.Seeding;

namespace PartyKernel.Infrastructure.Providers;

/// <summary>
/// Defines and registers access control permissions for the PartyKernel module.
/// </summary>
/// <remarks>
/// Owns permission definitions for party entities (individuals and organizations),
/// classification roles, relationships, contact mechanisms, and merge operations.
/// Discovered dynamically at startup via <see cref="IModulePermissionProvider"/> for automatic database seeding.
/// </remarks>
/// <summary>
/// Represents the PartyKernelPermissionProvider type.
/// </summary>
public sealed partial class PartyKernelPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Gets the unique logical module name associated with these permissions.
    /// </summary>
    public string ModuleName => "PartyKernel";

    /// <summary>
    /// Returns the complete collection of permission definitions owned by the PartyKernel module.
    /// </summary>
    /// <returns>A read-only list containing all party entity and relationship permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        var permissions = new List<PermissionDefinition>();
        permissions.AddRange(GetCorePartyPermissions());
        permissions.AddRange(GetRoleAndRelationshipPermissions());
        return permissions.AsReadOnly();
    }

    /// <summary>
    /// Retrieves permission definitions governing root parties, individuals (party people), and corporate entities (party organizations).
    /// </summary>
    /// <returns>A collection of permission definitions covering base party records, people, and organizations.</returns>
    private static IEnumerable<PermissionDefinition> GetCorePartyPermissions() =>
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
        };
}
