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
            // â”€â”€ Party Roles â”€â”€
            new(
                Resource: "party-roles",
                Action: "view",
                DescriptionEn: "View the list of Party Roles and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Party Roles",
                NameAr: "Ø¹Ø±Ø¶ Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "create",
                DescriptionEn: "Create new Party Roles records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Party Roles",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "update",
                DescriptionEn: "Modify existing Party Roles details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Party Roles",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-roles",
                Action: "delete",
                DescriptionEn: "Delete a Party Roles record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Party Roles",
                NameAr: "Ø­Ø°Ù Ø£Ø¯ÙˆØ§Ø± Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // â”€â”€ Party Relationships â”€â”€
            new(
                Resource: "party-relationships",
                Action: "view",
                DescriptionEn: "View the list of Party Relationships and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Party Relationships",
                NameAr: "Ø¹Ø±Ø¶ Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "create",
                DescriptionEn: "Create new Party Relationships records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Party Relationships",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "update",
                DescriptionEn: "Modify existing Party Relationships details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Party Relationships",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "party-relationships",
                Action: "delete",
                DescriptionEn: "Delete a Party Relationships record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Party Relationships",
                NameAr: "Ø­Ø°Ù Ø¹Ù„Ø§Ù‚Ø§Øª Ø§Ù„Ø£Ø·Ø±Ø§Ù",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // â”€â”€ Contact Points â”€â”€
            new(
                Resource: "contact-points",
                Action: "view",
                DescriptionEn: "View the list of Contact Points and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„ ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Contact Points",
                NameAr: "Ø¹Ø±Ø¶ Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "create",
                DescriptionEn: "Create new Contact Points records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„ Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Contact Points",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "update",
                DescriptionEn: "Modify existing Contact Points details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„ Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Contact Points",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "contact-points",
                Action: "delete",
                DescriptionEn: "Delete a Contact Points record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„ (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Contact Points",
                NameAr: "Ø­Ø°Ù Ù†Ù‚Ø§Ø· Ø§Ù„Ø§ØªØµØ§Ù„",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),

            // â”€â”€ Merge Candidates â”€â”€
            new(
                Resource: "merge-candidates",
                Action: "view",
                DescriptionEn: "View the list of Merge Candidates and their basic information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ù‚Ø§Ø¦Ù…Ø© Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬ ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ù… Ø§Ù„Ø£Ø³Ø§Ø³ÙŠØ©.",
                NameEn: "View Merge Candidates",
                NameAr: "Ø¹Ø±Ø¶ Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "create",
                DescriptionEn: "Create new Merge Candidates records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬ Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Merge Candidates",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "update",
                DescriptionEn: "Modify existing Merge Candidates details.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙØ§ØµÙŠÙ„ Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬ Ø§Ù„Ø­Ø§Ù„ÙŠ.",
                NameEn: "Update Merge Candidates",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            ),
            new(
                Resource: "merge-candidates",
                Action: "delete",
                DescriptionEn: "Delete a Merge Candidates record (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„ Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬ (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Merge Candidates",
                NameAr: "Ø­Ø°Ù Ù…Ø±Ø´Ø­Ùˆ Ø§Ù„Ø¯Ù…Ø¬",
                Category: "PartyKernel Management",
                RequiredModule: "PartyKernel"
            )
        };
}
