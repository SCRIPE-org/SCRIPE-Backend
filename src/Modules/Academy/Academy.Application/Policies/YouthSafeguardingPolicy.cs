using Core.Application.Abstractions;
using Academy.Application.DTOs;

namespace Academy.Application.Policies;

/// <summary>
/// Server-authoritative contextual parameters for youth safeguarding evaluation.
/// Prevents caller-supplied booleans from dictating security authority.
/// </summary>
public sealed record YouthSafeguardingContext(
    ICurrentUser User,
    Guid TargetTenantId,
    Guid? TargetAthleteId = null,
    bool IsAssignedCoachForSession = false,
    bool HasEmergencyCarePurpose = false,
    bool HasAuditedPlatformOverride = false
);

/// <summary>
/// Server-authoritative youth safeguarding and data minimization policy.
/// Mandates that minors' PII (National ID, Medical alerts, Guardian contact details)
/// is stripped fail-closed unless the caller possesses explicit, purpose-bound authority.
///
/// Invariants:
/// 1. Deny sensitive-field exposure by default even for general Admin/Director/Tenant Admin.
/// 2. NationalId requires explicit compliance/identity PII authority; never exposed to coaches/general admin.
/// 3. Medical notes/alerts are exposed to safeguarding officers AND to assigned delivery coaches during
///    active sessions for child physical safety.
/// 4. Guardian private phone requires safeguarding or enrollment management authority, or assigned coach emergency care.
/// 5. System protected admin does NOT receive minor PII without an audited platform override contract.
/// 6. Cross-tenant callers receive null/fail-closed projection.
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
    /// Authoritative server-side evaluation of whether a person is a minor (< 18 years old)
    /// based on DateOfBirth relative to today (or optional reference date).
    /// </summary>
    public static bool IsMinorByDateOfBirth(DateOnly dateOfBirth, DateOnly? referenceDate = null)
    {
        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }
        return age < 18;
    }

    /// <summary>
    /// Sanitizes an athlete record according to the calling user's contextual server-side grants.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeForUser(
        YouthAthleteRecord athlete,
        ICurrentUser user,
        Guid targetTenantId,
        bool isAssignedCoachForSession = false,
        bool hasEmergencyCarePurpose = false,
        bool hasAuditedPlatformOverride = false)
    {
        var context = new YouthSafeguardingContext(
            User: user,
            TargetTenantId: targetTenantId,
            TargetAthleteId: athlete.AthleteId,
            IsAssignedCoachForSession: isAssignedCoachForSession,
            HasEmergencyCarePurpose: hasEmergencyCarePurpose,
            HasAuditedPlatformOverride: hasAuditedPlatformOverride
        );

        return SanitizeWithContext(athlete, context);
    }

    /// <summary>
    /// Sanitizes an athlete record with an explicit YouthSafeguardingContext.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeWithContext(
        YouthAthleteRecord athlete,
        YouthSafeguardingContext context)
    {
        // 0. Boundary fail-closed: unauthenticated, null tenant, or cross-tenant caller
        if (context.TargetTenantId == Guid.Empty || !context.User.CanAccessTenant(context.TargetTenantId))
        {
            return ToRedactedView(athlete, redactAll: true);
        }

        // 1. Audited platform override pathway (strictly audited; not a routine admin flag)
        if (context.HasAuditedPlatformOverride && context.User.IsSystemProtectedAdmin)
        {
            return ToUnredactedView(athlete);
        }

        // 2. Build restricted fields set based on purpose-specific grants
        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Inherit any explicit user-level Field-Level Security restrictions
        if (context.User.RestrictedFields != null)
        {
            if (context.User.RestrictedFields.TryGetValue(ResourceName, out var athleteRestrictions) && athleteRestrictions != null)
            {
                foreach (var field in athleteRestrictions)
                {
                    restricted.Add(field);
                }
            }

            if (context.User.RestrictedFields.TryGetValue("party-people", out var peopleRestrictions) && peopleRestrictions != null)
            {
                foreach (var field in peopleRestrictions)
                {
                    restricted.Add(field);
                }
            }
        }

        // 3. Purpose 1: Government National ID (highest sensitivity)
        // Only compliance officers / explicit DSR / PII managers can view National ID.
        // General Academy Admin, Director, Coaches, and Tenant Admins are DENIED National ID by default.
        var canViewNationalId = context.User.HasPermission("compliance.dsr.view") ||
                                context.User.HasPermission("party.people.manage-pii");

        if (!canViewNationalId)
        {
            restricted.Add("NationalId");
        }

        // 4. Purpose 2: Medical Notes & Safeguarding Alerts (safety-critical)
        // Exposed to:
        // - Safeguarding / compliance officers ("compliance.dsr.view", "academy-safeguarding.view")
        // - Assigned delivery coach during authorized training/session ("academy-attendance.record" or "academy-sessions.view" + IsAssignedCoachForSession)
        var canViewMedicalNotes = context.User.HasPermission("compliance.dsr.view") ||
                                  context.User.HasPermission("academy-safeguarding.view") ||
                                  (context.IsAssignedCoachForSession &&
                                   (context.User.HasPermission("academy-attendance.record") ||
                                    context.User.HasPermission("academy-sessions.view")));

        if (!canViewMedicalNotes)
        {
            restricted.Add("MedicalNotes");
        }

        // 5. Purpose 3: Guardian Private Contact (Phone)
        // Exposed to:
        // - Safeguarding / compliance officers
        // - Authorized enrollment intake managers ("academy-enrollments.create", "academy-enrollments.update")
        // - Assigned coach in emergency care context
        var canViewGuardianPhone = context.User.HasPermission("compliance.dsr.view") ||
                                   context.User.HasPermission("academy-safeguarding.view") ||
                                   context.User.HasPermission("academy-enrollments.create") ||
                                   context.User.HasPermission("academy-enrollments.update") ||
                                   (context.IsAssignedCoachForSession && context.HasEmergencyCarePurpose &&
                                    context.User.HasPermission("academy-attendance.record"));

        if (!canViewGuardianPhone)
        {
            restricted.Add("GuardianPhone");
        }

        // 6. Purpose 4: Guardian Name (Authorized Pickup)
        // Exposed to:
        // - Anyone with enrollment/group/attendance view permissions for authorized pickup
        var canViewGuardianName = context.User.HasPermission("academy-enrollments.view") ||
                                  context.User.HasPermission("academy-attendance.view") ||
                                  context.User.HasPermission("academy-groups.view") ||
                                  context.User.HasPermission("academy-overview.view");

        if (!canViewGuardianName)
        {
            restricted.Add("GuardianName");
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

    private static SanitizedYouthAthleteView ToRedactedView(YouthAthleteRecord athlete, bool redactAll)
    {
        if (redactAll)
        {
            return new SanitizedYouthAthleteView(
                AthleteId: athlete.AthleteId,
                FullName: "[REDACTED OUT OF SCOPE]",
                DateOfBirth: DateOnly.MinValue,
                JerseyNumber: null,
                AttendanceStatus: "Unauthorized",
                NationalId: null,
                MedicalNotes: null,
                GuardianName: null,
                GuardianPhone: null
            );
        }

        return SanitizeForRestrictedFields(athlete, SensitiveFields);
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
