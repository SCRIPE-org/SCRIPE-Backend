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

    private static readonly (string Resource, string NameEn, string NameAr)[] Resources =
    [
        ("parties", "Parties", "الأطراف"),
        ("party-people", "Party People", "أطراف الأفراد"),
        ("party-organizations", "Party Organizations", "أطراف المؤسسات"),
        ("party-roles", "Party Roles", "أدوار الأطراف"),
        ("party-relationships", "Party Relationships", "علاقات الأطراف"),
        ("contact-points", "Contact Points", "نقاط الاتصال"),
        ("merge-candidates", "Merge Candidates", "مرشحو الدمج"),
    ];

    private static readonly (string Action, string NameEnPrefix, string NameArPrefix, string DescEnTemplate, string DescArTemplate)[] Actions =
    [
        ("view", "View", "عرض", "View the list of {0} and their basic information.", "عرض قائمة {0} ومعلوماتهم الأساسية."),
        ("create", "Create", "إنشاء", "Create new {0} records.", "إنشاء سجلات {0} جديدة."),
        ("update", "Update", "تعديل", "Modify existing {0} details.", "تعديل تفاصيل {0} الحالي."),
        ("delete", "Delete", "حذف", "Delete a {0} record (soft delete).", "حذف سجل {0} (حذف مؤقت)."),
    ];

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        Resources
            .SelectMany(r => Actions.Select(a => new PermissionDefinition(
                Resource: r.Resource,
                Action: a.Action,
                DescriptionEn: string.Format(a.DescEnTemplate, r.NameEn),
                DescriptionAr: string.Format(a.DescArTemplate, r.NameAr),
                NameEn: $"{a.NameEnPrefix} {r.NameEn}",
                NameAr: $"{a.NameArPrefix} {r.NameAr}",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            )))
            .ToList()
            .AsReadOnly();
}
