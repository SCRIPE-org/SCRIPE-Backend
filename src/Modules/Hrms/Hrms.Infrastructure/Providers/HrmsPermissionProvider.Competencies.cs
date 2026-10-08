using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Represents the HrmsPermissionProvider type.
/// </summary>
public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Retrieves permission definitions governing staff professional competencies, qualifications, credentials, and scheduling availability.
    /// </summary>
    /// <returns>A collection of permission definitions covering competencies, qualifications, certifications, and availability windows.</returns>
    private static IEnumerable<PermissionDefinition> GetCompetencyAndAvailabilityPermissions() =>
        new List<PermissionDefinition>
        {
            // â”€â”€ Staff Competencies â”€â”€
            new(
                Resource: "staff-competencies",
                Action: "view",
                DescriptionEn: "View Staff Competencies records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Staff Competencies",
                NameAr: "Ø¹Ø±Ø¶ ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "create",
                DescriptionEn: "Create new Staff Competencies records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Staff Competencies",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "update",
                DescriptionEn: "Update existing Staff Competencies records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Staff Competencies",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "delete",
                DescriptionEn: "Delete Staff Competencies records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Staff Competencies",
                NameAr: "Ø­Ø°Ù ÙƒÙØ§Ø¡Ø§Øª Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // â”€â”€ Qualifications â”€â”€
            new(
                Resource: "qualifications",
                Action: "view",
                DescriptionEn: "View Qualifications records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Qualifications",
                NameAr: "Ø¹Ø±Ø¶ Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "create",
                DescriptionEn: "Create new Qualifications records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Qualifications",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "update",
                DescriptionEn: "Update existing Qualifications records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Qualifications",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "delete",
                DescriptionEn: "Delete Qualifications records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Qualifications",
                NameAr: "Ø­Ø°Ù Ø§Ù„Ù…Ø¤Ù‡Ù„Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // â”€â”€ Certifications â”€â”€
            new(
                Resource: "certifications",
                Action: "view",
                DescriptionEn: "View Certifications records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Certifications",
                NameAr: "Ø¹Ø±Ø¶ Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "create",
                DescriptionEn: "Create new Certifications records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Certifications",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "update",
                DescriptionEn: "Update existing Certifications records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Certifications",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "delete",
                DescriptionEn: "Delete Certifications records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Certifications",
                NameAr: "Ø­Ø°Ù Ø§Ù„Ø´Ù‡Ø§Ø¯Ø§Øª",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // â”€â”€ Staff Availabilities â”€â”€
            new(
                Resource: "staff-availabilities",
                Action: "view",
                DescriptionEn: "View Staff Availabilities records and their information.",
                DescriptionAr: "Ø¹Ø±Ø¶ Ø³Ø¬Ù„Ø§Øª Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† ÙˆÙ…Ø¹Ù„ÙˆÙ…Ø§ØªÙ‡Ø§.",
                NameEn: "View Staff Availabilities",
                NameAr: "Ø¹Ø±Ø¶ Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "create",
                DescriptionEn: "Create new Staff Availabilities records.",
                DescriptionAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø³Ø¬Ù„Ø§Øª Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø¬Ø¯ÙŠØ¯Ø©.",
                NameEn: "Create Staff Availabilities",
                NameAr: "Ø¥Ù†Ø´Ø§Ø¡ Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "update",
                DescriptionEn: "Update existing Staff Availabilities records.",
                DescriptionAr: "ØªØ¹Ø¯ÙŠÙ„ Ø³Ø¬Ù„Ø§Øª Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† Ø§Ù„Ø­Ø§Ù„ÙŠØ©.",
                NameEn: "Update Staff Availabilities",
                NameAr: "ØªØ¹Ø¯ÙŠÙ„ Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "delete",
                DescriptionEn: "Delete Staff Availabilities records (soft delete).",
                DescriptionAr: "Ø­Ø°Ù Ø³Ø¬Ù„Ø§Øª Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ† (Ø­Ø°Ù Ù…Ø¤Ù‚Øª).",
                NameEn: "Delete Staff Availabilities",
                NameAr: "Ø­Ø°Ù Ø£ÙˆÙ‚Ø§Øª ØªÙˆÙØ± Ø§Ù„Ù…ÙˆØ¸ÙÙŠÙ†",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            )
        };
}
