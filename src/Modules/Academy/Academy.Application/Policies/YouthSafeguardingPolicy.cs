using Academy.Application.DTOs;
using Core.Application.Abstractions;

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
        "GuardianName",
        "EmergencyContactName",
        "EmergencyContactPhone",
    };

    /// <summary>
    /// Authoritative server-side evaluation of whether a person is a minor (&lt; 18 years old)
    /// based on DateOfBirth relative to today (or optional reference date).
    /// </summary>
    public static bool IsMinorByDateOfBirth(DateOnly dateOfBirth, DateOnly? referenceDate = null)
    {
        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return Core.Domain.Utilities.AgePolicy.IsMinor(dateOfBirth, today, 18);
    }

    /// <summary>
    /// Determines whether the caller is authorized to inspect private guardian/emergency contact phone numbers.
    /// </summary>
    public static bool HasGuardianPhoneAuthority(YouthSafeguardingContext context) =>
        context.User.HasPermission("compliance_dsr.view")
        || context.User.HasPermission("academy-safeguarding.view")
        || context.User.HasPermission("academy-enrollments.create")
        || context.User.HasPermission("academy-enrollments.update")
        || (
            context.IsAssignedCoachForSession
            && context.HasEmergencyCarePurpose
            && context.User.HasPermission("academy-attendance.record")
        );

    /// <summary>
    /// Sanitizes an athlete record according to the calling user's contextual server-side grants,
    /// recording an immutable security audit event when a platform override pathway is exercised.
    /// </summary>
    public static async Task<SanitizedYouthAthleteView> SanitizeForUserAsync(
        YouthAthleteRecord athlete,
        ICurrentUser user,
        Guid targetTenantId,
        IAuditService? auditService,
        bool isAssignedCoachForSession = false,
        bool hasEmergencyCarePurpose = false,
        bool hasAuditedPlatformOverride = false,
        CancellationToken ct = default
    )
    {
        var context = new YouthSafeguardingContext(
            User: user,
            TargetTenantId: targetTenantId,
            TargetAthleteId: athlete.AthleteId,
            IsAssignedCoachForSession: isAssignedCoachForSession,
            HasEmergencyCarePurpose: hasEmergencyCarePurpose,
            HasAuditedPlatformOverride: hasAuditedPlatformOverride
        );

        var auditVerified = false;
        if (
            auditService is not null
            && context.TargetTenantId != Guid.Empty
            && context.User.CanAccessTenant(context.TargetTenantId)
            && context.HasAuditedPlatformOverride
            && context.User.IsSystemProtectedAdmin
        )
        {
            await auditService.LogSecurityEventAsync(
                "ACADEMY_SAFEGUARDING_PLATFORM_OVERRIDE",
                $"TenantId={context.TargetTenantId};AthleteId={context.TargetAthleteId};ActorId={context.User.Id}",
                ct
            );
            auditVerified = true;
        }

        return SanitizeWithContextInternal(athlete, context, overrideAuditVerified: auditVerified);
    }

    /// <summary>
    /// Sanitizes an athlete record according to the calling user's contextual server-side grants.
    /// Platform overrides fail closed on this synchronous overload because no audit service is supplied.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeForUser(
        YouthAthleteRecord athlete,
        ICurrentUser user,
        Guid targetTenantId,
        bool isAssignedCoachForSession = false,
        bool hasEmergencyCarePurpose = false,
        bool hasAuditedPlatformOverride = false
    )
    {
        var context = new YouthSafeguardingContext(
            User: user,
            TargetTenantId: targetTenantId,
            TargetAthleteId: athlete.AthleteId,
            IsAssignedCoachForSession: isAssignedCoachForSession,
            HasEmergencyCarePurpose: hasEmergencyCarePurpose,
            HasAuditedPlatformOverride: false
        );

        return SanitizeWithContextInternal(athlete, context, overrideAuditVerified: false);
    }

    /// <summary>
    /// Sanitizes an athlete record with an explicit YouthSafeguardingContext.
    /// Platform overrides fail closed unless executed through <see cref="SanitizeForUserAsync"/> with a durable audit log write.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeWithContext(
        YouthAthleteRecord athlete,
        YouthSafeguardingContext context
    ) => SanitizeWithContextInternal(athlete, context, overrideAuditVerified: false);

    /// <summary>
    /// Computes the set of athlete fields restricted for the specified safeguarding context.
    /// </summary>
    public static IReadOnlySet<string> GetRestrictedFieldsForContext(
        YouthSafeguardingContext context
    )
    {
        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (
            context.TargetTenantId == Guid.Empty
            || !context.User.CanAccessTenant(context.TargetTenantId)
        )
        {
            foreach (var field in SensitiveFields)
            {
                restricted.Add(field);
            }

            return restricted;
        }

        if (context.User.RestrictedFields != null)
        {
            if (
                context.User.RestrictedFields.TryGetValue(ResourceName, out var athleteRestrictions)
                && athleteRestrictions != null
            )
            {
                foreach (var field in athleteRestrictions)
                {
                    restricted.Add(field);
                }
            }

            if (
                context.User.RestrictedFields.TryGetValue(
                    "person-profiles",
                    out var peopleRestrictions
                )
                && peopleRestrictions != null
            )
            {
                foreach (var field in peopleRestrictions)
                {
                    restricted.Add(field);
                }
            }
        }

        var canViewNationalId = context.User.HasPermission("compliance_dsr.view");
        if (!canViewNationalId)
        {
            restricted.Add("NationalId");
        }

        var canViewMedicalNotes =
            context.User.HasPermission("compliance_dsr.view")
            || context.User.HasPermission("academy-safeguarding.view")
            || (
                context.IsAssignedCoachForSession
                && (
                    context.User.HasPermission("academy-attendance.record")
                    || context.User.HasPermission("academy-sessions.view")
                )
            );
        if (!canViewMedicalNotes)
        {
            restricted.Add("MedicalNotes");
        }

        if (!HasGuardianPhoneAuthority(context))
        {
            restricted.Add("GuardianPhone");
            restricted.Add("EmergencyContactName");
            restricted.Add("EmergencyContactPhone");
        }

        var canViewGuardianName =
            context.User.HasPermission("academy-enrollments.view")
            || context.User.HasPermission("academy-attendance.view")
            || context.User.HasPermission("academy-groups.view")
            || context.User.HasPermission("academy-overview.view");
        if (!canViewGuardianName)
        {
            restricted.Add("GuardianName");
        }

        return restricted;
    }

    private static SanitizedYouthAthleteView SanitizeWithContextInternal(
        YouthAthleteRecord athlete,
        YouthSafeguardingContext context,
        bool overrideAuditVerified
    )
    {
        if (
            context.TargetTenantId == Guid.Empty
            || !context.User.CanAccessTenant(context.TargetTenantId)
        )
        {
            return ToRedactedView(athlete, redactAll: true);
        }

        if (
            overrideAuditVerified
            && context.HasAuditedPlatformOverride
            && context.User.IsSystemProtectedAdmin
        )
        {
            return ToUnredactedView(athlete);
        }

        var restricted = GetRestrictedFieldsForContext(context);
        return SanitizeForRestrictedFields(athlete, restricted);
    }

    /// <summary>
    /// Sanitizes an athlete record against an explicit collection of restricted field names.
    /// </summary>
    public static SanitizedYouthAthleteView SanitizeForRestrictedFields(
        YouthAthleteRecord athlete,
        IReadOnlyCollection<string>? restrictedFields
    )
    {
        var fields = restrictedFields ?? Array.Empty<string>();
        var isNationalIdRestricted = fields.Contains(
            "NationalId",
            StringComparer.OrdinalIgnoreCase
        );
        var isMedicalRestricted = fields.Contains("MedicalNotes", StringComparer.OrdinalIgnoreCase);
        var isGuardianPhoneRestricted = fields.Contains(
            "GuardianPhone",
            StringComparer.OrdinalIgnoreCase
        );
        var isGuardianNameRestricted = fields.Contains(
            "GuardianName",
            StringComparer.OrdinalIgnoreCase
        );
        var isEmergencyNameRestricted =
            isGuardianPhoneRestricted
            || fields.Contains("EmergencyContactName", StringComparer.OrdinalIgnoreCase);
        var isEmergencyPhoneRestricted =
            isGuardianPhoneRestricted
            || fields.Contains("EmergencyContactPhone", StringComparer.OrdinalIgnoreCase);

        return new SanitizedYouthAthleteView(
            AthleteId: athlete.AthleteId,
            FullName: athlete.FullName,
            DateOfBirth: athlete.DateOfBirth,
            JerseyNumber: athlete.JerseyNumber,
            AttendanceStatus: athlete.AttendanceStatus,
            NationalId: isNationalIdRestricted ? null : athlete.NationalId,
            MedicalNotes: isMedicalRestricted ? null : athlete.MedicalNotes,
            GuardianName: isGuardianNameRestricted ? null : athlete.GuardianName,
            GuardianPhone: isGuardianPhoneRestricted ? null : athlete.GuardianPhone,
            EmergencyContactName: isEmergencyNameRestricted ? null : athlete.EmergencyContactName,
            EmergencyContactPhone: isEmergencyPhoneRestricted ? null : athlete.EmergencyContactPhone
        );
    }

    private static SanitizedYouthAthleteView ToRedactedView(
        YouthAthleteRecord athlete,
        bool redactAll
    )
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
                GuardianPhone: null,
                EmergencyContactName: null,
                EmergencyContactPhone: null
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
            GuardianPhone: athlete.GuardianPhone,
            EmergencyContactName: athlete.EmergencyContactName,
            EmergencyContactPhone: athlete.EmergencyContactPhone
        );
}
