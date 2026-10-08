using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Defines and registers access control permissions for the HRMS module.
/// </summary>
/// <remarks>
/// Owns permission definitions for staff profiles, employment agreements, department assignments,
/// competencies, professional credentials, and scheduled availability windows.
/// Discovered at application startup via <see cref="IModulePermissionProvider"/> for automatic database seeding.
/// </remarks>
/// <summary>
/// Represents the HrmsPermissionProvider type.
/// </summary>
public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Gets the unique logical module name associated with these permissions.
    /// </summary>
    public string ModuleName => "Hrms";

    /// <summary>
    /// Returns the complete list of permission definitions owned by the HRMS module.
    /// </summary>
    /// <returns>A read-only list containing all staff and professional qualification permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        var permissions = new List<PermissionDefinition>();
        permissions.AddRange(GetStaffCorePermissions());
        permissions.AddRange(GetCompetencyAndAvailabilityPermissions());
        return permissions.AsReadOnly();
    }

    /// <summary>
    /// Retrieves permission definitions governing staff member identities, employment records, and departmental assignments.
    /// </summary>
    /// <returns>A collection of permission definitions covering core staff records, contracts, and assignments.</returns>
    private static IEnumerable<PermissionDefinition> GetStaffCorePermissions() =>
        new List<PermissionDefinition>
        {
            // â”€â”€ Staff Members â”€â”€
            new(
                Resource: "staff-members",
                Action: "view",
                DescriptionEn: "View Staff Members records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ† ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Staff Members",
                NameAr: "Ø¹Ø±Ø¶ Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "create",
                DescriptionEn: "Create new Staff Members records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ† Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Staff Members",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "update",
                DescriptionEn: "Update existing Staff Members records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ† Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Staff Members",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "delete",
                DescriptionEn: "Delete Staff Members records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ† (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Staff Members",
                NameAr: "Ø­Ø°Ù Ø§Ù„Ù…ÙˆØ¸ÙÙˆÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // â”€â”€ Employment Records â”€â”€
            new(
                Resource: "employment-records",
                Action: "view",
                DescriptionEn: "View Employment Records records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Employment Records",
                NameAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "create",
                DescriptionEn: "Create new Employment Records records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Employment Records",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "update",
                DescriptionEn: "Update existing Employment Records records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Employment Records",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "delete",
                DescriptionEn: "Delete Employment Records records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Employment Records",
                NameAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø§Ù„ØªÙˆØ¸ÙŠÙ",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // â”€â”€ Staff Assignments â”€â”€
            new(
                Resource: "staff-assignments",
                Action: "view",
                DescriptionEn: "View Staff Assignments records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Staff Assignments",
                NameAr: "Ø¹Ø±Ø¶ ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "create",
                DescriptionEn: "Create new Staff Assignments records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Staff Assignments",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "update",
                DescriptionEn: "Update existing Staff Assignments records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Staff Assignments",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "delete",
                DescriptionEn: "Delete Staff Assignments records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Staff Assignments",
                NameAr: "Ø­Ø°Ù ØªÙƒÙ„ÙŠÙØ§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
        };
}
