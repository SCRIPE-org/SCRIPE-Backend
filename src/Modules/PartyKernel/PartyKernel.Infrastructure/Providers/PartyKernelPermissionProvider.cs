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
            // ── Contacts (Parties) ──
            new(
                Resource: "parties",
                Action: "view",
                DescriptionEn: "View the Contacts directory, overview, and basic contact profiles.",
                DescriptionAr: "عرض دليل جهات الاتصال والنظرة العامة والملفات الأساسية.",
                NameEn: "View Contacts",
                NameAr: "عرض جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "parties",
                Action: "create",
                DescriptionEn: "Create new contact records.",
                DescriptionAr: "إنشاء سجلات جهات اتصال جديدة.",
                NameEn: "Create Contacts",
                NameAr: "إنشاء جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "parties",
                Action: "update",
                DescriptionEn: "Modify existing contact profiles.",
                DescriptionAr: "تعديل ملفات جهات الاتصال الحالية.",
                NameEn: "Update Contacts",
                NameAr: "تعديل جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "parties",
                Action: "delete",
                DescriptionEn: "Delete a contact record (soft delete).",
                DescriptionAr: "حذف سجل جهة اتصال (حذف مؤقت).",
                NameEn: "Delete Contacts",
                NameAr: "حذف جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "parties",
                Action: "audit",
                DescriptionEn: "View contact identity integrity audit and activity diagnostics.",
                DescriptionAr: "عرض تدقيق سلامة هوية جهات الاتصال وتشخيصات النشاط.",
                NameEn: "Audit Contacts",
                NameAr: "تدقيق جهات الاتصال",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Individual Contacts (Party People) ──
            new(
                Resource: "party-people",
                Action: "view",
                DescriptionEn: "View individual person identity details and authorized personal attributes.",
                DescriptionAr: "عرض تفاصيل هوية الأفراد والسمات الشخصية المصرح بها.",
                NameEn: "View Individual Contacts",
                NameAr: "عرض جهات اتصال الأفراد",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-people",
                Action: "create",
                DescriptionEn: "Create new individual person contact records.",
                DescriptionAr: "إنشاء سجلات جهات اتصال أفراد جديدة.",
                NameEn: "Create Individual Contacts",
                NameAr: "إنشاء جهات اتصال الأفراد",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-people",
                Action: "update",
                DescriptionEn: "Modify existing individual person contact details.",
                DescriptionAr: "تعديل تفاصيل جهات اتصال الأفراد الحالية.",
                NameEn: "Update Individual Contacts",
                NameAr: "تعديل جهات اتصال الأفراد",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-people",
                Action: "delete",
                DescriptionEn: "Delete an individual person contact record (soft delete).",
                DescriptionAr: "حذف سجل جهة اتصال فرد (حذف مؤقت).",
                NameEn: "Delete Individual Contacts",
                NameAr: "حذف جهات اتصال الأفراد",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Organization Contacts (Party Organizations) ──
            new(
                Resource: "party-organizations",
                Action: "view",
                DescriptionEn: "View organization contact details, legal name, and tax identifier.",
                DescriptionAr: "عرض تفاصيل جهات اتصال المؤسسات والاسم القانوني والرقم الضريبي.",
                NameEn: "View Organization Contacts",
                NameAr: "عرض جهات اتصال المؤسسات",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-organizations",
                Action: "create",
                DescriptionEn: "Create new organization contact records.",
                DescriptionAr: "إنشاء سجلات جهات اتصال مؤسسات جديدة.",
                NameEn: "Create Organization Contacts",
                NameAr: "إنشاء جهات اتصال المؤسسات",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-organizations",
                Action: "update",
                DescriptionEn: "Modify existing organization contact details.",
                DescriptionAr: "تعديل تفاصيل جهات اتصال المؤسسات الحالية.",
                NameEn: "Update Organization Contacts",
                NameAr: "تعديل جهات اتصال المؤسسات",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-organizations",
                Action: "delete",
                DescriptionEn: "Delete an organization contact record (soft delete).",
                DescriptionAr: "حذف سجل جهة اتصال مؤسسة (حذف مؤقت).",
                NameEn: "Delete Organization Contacts",
                NameAr: "حذف جهات اتصال المؤسسات",
                Category: "Contacts Management",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            // ── Data Exchange (.import / .export) ──
            new(
                Resource: "parties",
                Action: "import",
                DescriptionEn: "Bulk import root parties via Data Exchange Studio.",
                DescriptionAr: "استيراد الأطراف الأساسية بشكل جماعي عبر استوديو تبادل البيانات.",
                NameEn: "Import Contacts Directory",
                NameAr: "استيراد دليل جهات الاتصال",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.DataImport"
            ),
            new(
                Resource: "parties",
                Action: "export",
                DescriptionEn: "Export root parties via Data Exchange Studio.",
                DescriptionAr: "تصدير الأطراف الأساسية عبر استوديو تبادل البيانات.",
                NameEn: "Export Contacts Directory",
                NameAr: "تصدير دليل جهات الاتصال",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-people",
                Action: "import",
                DescriptionEn: "Bulk import individual person profiles via Data Exchange Studio.",
                DescriptionAr: "استيراد ملفات الأفراد بشكل جماعي عبر استوديو تبادل البيانات.",
                NameEn: "Import Individual Contacts",
                NameAr: "استيراد جهات اتصال الأفراد",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.DataImport"
            ),
            new(
                Resource: "party-people",
                Action: "export",
                DescriptionEn: "Export individual person profiles via Data Exchange Studio.",
                DescriptionAr: "تصدير ملفات الأفراد عبر استوديو تبادل البيانات.",
                NameEn: "Export Individual Contacts",
                NameAr: "تصدير جهات اتصال الأفراد",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
            new(
                Resource: "party-organizations",
                Action: "import",
                DescriptionEn: "Bulk import organization profiles via Data Exchange Studio.",
                DescriptionAr: "استيراد ملفات المؤسسات بشكل جماعي عبر استوديو تبادل البيانات.",
                NameEn: "Import Organization Contacts",
                NameAr: "استيراد جهات اتصال المؤسسات",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.DataImport"
            ),
            new(
                Resource: "party-organizations",
                Action: "export",
                DescriptionEn: "Export organization profiles via Data Exchange Studio.",
                DescriptionAr: "تصدير ملفات المؤسسات عبر استوديو تبادل البيانات.",
                NameEn: "Export Organization Contacts",
                NameAr: "تصدير جهات اتصال المؤسسات",
                Category: "Contacts Data Exchange",
                RequiredModule: "PartyKernel",
                RequiredFeature: "PartyKernel.Enabled"
            ),
        };
}
