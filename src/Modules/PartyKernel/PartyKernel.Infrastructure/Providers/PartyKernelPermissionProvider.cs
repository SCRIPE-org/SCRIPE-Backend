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
            // â”€â”€ Parties â”€â”€
            new(
                Resource: "parties",
                Action: "view",
                DescriptionEn: "View the list of Parties and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ø§Ù„Ø£Ø·Ø±Ø§Ù ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Parties",
                NameAr: "Ø¹Ø±Ø¶ Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "create",
                DescriptionEn: "Create new Parties records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Parties",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "update",
                DescriptionEn: "Modify existing Parties details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Parties",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "parties",
                Action: "delete",
                DescriptionEn: "Delete a Parties record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ø§Ù„Ø£Ø·Ø±Ø§Ù (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Parties",
                NameAr: "Ø­Ø°Ù Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // â”€â”€ Party People â”€â”€
            new(
                Resource: "party-people",
                Action: "view",
                DescriptionEn: "View the list of Party People and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯ ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Party People",
                NameAr: "Ø¹Ø±Ø¶ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "create",
                DescriptionEn: "Create new Party People records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯ Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Party People",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "update",
                DescriptionEn: "Modify existing Party People details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯ Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Party People",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-people",
                Action: "delete",
                DescriptionEn: "Delete a Party People record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯ (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Party People",
                NameAr: "Ø­Ø°Ù Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø£ÙØ±Ø§Ø¯",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // â”€â”€ Party Organizations â”€â”€
            new(
                Resource: "party-organizations",
                Action: "view",
                DescriptionEn: "View the list of Party Organizations and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Party Organizations",
                NameAr: "Ø¹Ø±Ø¶ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "create",
                DescriptionEn: "Create new Party Organizations records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Party Organizations",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "update",
                DescriptionEn: "Modify existing Party Organizations details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Party Organizations",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-organizations",
                Action: "delete",
                DescriptionEn: "Delete a Party Organizations record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Party Organizations",
                NameAr: "Ø­Ø°Ù Ø£Ø·Ø±Ø§Ù Ø§Ù„Ù…Ø¤Ø³Ø³Ø§Øª",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
        };
}
