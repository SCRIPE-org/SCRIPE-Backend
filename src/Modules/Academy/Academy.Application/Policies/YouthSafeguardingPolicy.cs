using Core.Application.Abstractions;
using Academy.Application.DTOs;

namespace Academy.Application.Policies;

/// <summary>
/// Server-authoritative youth safeguarding and data minimization policy.
/// Mandates that minors' PII (National ID, Medical alerts, Guardian contact details)
/// is stripped fail-closed unless the caller possesses explicit safeguarding/intake authority.
/// </summary>
public static class YouthSafeguardingPolicy
{
    public const string ResourceName = "academy-athletes";

    public static readonly IReadOnlyList<string> SensitiveFields = new[]
    {
        "NationalId",
        "MedicalNotes",
        "GuardianPhone",
        "GuardianName"
    };

    /// <summary>
    /// Sanitizes an athlete record according to the calling user's server-side Field-Level Security (FLS) grants.
    /// System protected admin receives unredacted data.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeForUser(
        YouthAthleteRecord athlete,
        ICurrentUser user)
    {
        if (user.IsSystemProtectedAdmin)
        {
            return ToUnredactedView(athlete);
        }

        // Check if user has explicit restricted fields registered for academy-athletes or party-people
        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (user.RestrictedFields != null)
        {
            if (user.RestrictedFields.TryGetValue(ResourceName, out var athleteRestrictions) && athleteRestrictions != null)
            {
                foreach (var field in athleteRestrictions)
                {
                    restricted.Add(field);
                }
            }

            if (user.RestrictedFields.TryGetValue("party-people", out var peopleRestrictions) && peopleRestrictions != null)
            {
                foreach (var field in peopleRestrictions)
                {
                    restricted.Add(field);
                }
            }
        }

        // If user is a Coach without safeguarding or intake permissions, enforce default youth minimization
        var hasIntakeGrant = user.HasPermission("academy-enrollments.create") ||
                             user.HasPermission("academy-enrollments.update");
        var hasSafeguardingGrant = user.HasPermission("compliance.dsr.view") ||
                                   user.HasPermission("academy-overview.view") && user.IsAdmin;

        if (!hasIntakeGrant && !hasSafeguardingGrant)
        {
            restricted.Add("NationalId");
            restricted.Add("MedicalNotes");
            restricted.Add("GuardianPhone");
        }

        return SanitizeForRestrictedFields(athlete, restricted);
    }

    /// <summary>
    /// Sanitizes an athlete record against an explicit collection of restricted field names.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeForRestrictedFields(
        YouthAthleteRecord athlete,
        IReadOnlyCollection<string>? restrictedFields)
    {
        var fields = restrictedFields ?? Array.Empty<string>();
        var isNationalIdRestricted = fields.Contains("NationalId", StringComparer.OrdinalIgnoreCase);
        var isMedicalRestricted = fields.Contains("MedicalNotes", StringComparer.OrdinalIgnoreCase);
        var isGuardianPhoneRestricted = fields.Contains("GuardianPhone", StringComparer.OrdinalIgnoreCase);
        var isGuardianNameRestricted = fields.Contains("GuardianName", StringComparer.OrdinalIgnoreCase);

        return new SanitizedYouthAthleteView(
            AthleteId: athlete.AthleteId,
            FullName: athlete.FullName,
            DateOfBirth: athlete.DateOfBirth,
            JerseyNumber: athlete.JerseyNumber,
            AttendanceStatus: athlete.AttendanceStatus,
            NationalId: isNationalIdRestricted ? null : athlete.NationalId,
            MedicalNotes: isMedicalRestricted ? null : athlete.MedicalNotes,
            GuardianName: isGuardianNameRestricted ? null : athlete.GuardianName,
            GuardianPhone: isGuardianPhoneRestricted ? null : athlete.GuardianPhone
        );
    }

    private static SanitizedYouthAthleteView ToUnredactedView(YouthAthleteRecord athlete) =>
        new(
            AthleteId: athlete.AthleteId,
            FullName: athlete.FullName,
            DateOfBirth: athlete.DateOfBirth,
            JerseyNumber: athlete.JerseyNumber,
            AttendanceStatus: athlete.AttendanceStatus,
            NationalId: athlete.NationalId,
            MedicalNotes: athlete.MedicalNotes,
            GuardianName: athlete.GuardianName,
            GuardianPhone: athlete.GuardianPhone
        );
}
