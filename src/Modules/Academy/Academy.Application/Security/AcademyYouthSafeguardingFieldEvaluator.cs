using Academy.Application.Policies;
using Core.Application.Abstractions;
using Core.Application.Security;

namespace Academy.Application.Security;

/// <summary>
/// Evaluates contextual Youth Safeguarding field restrictions for Academy minor/athlete data
/// using <see cref="YouthSafeguardingPolicy"/> and server-side assignment scope checks.
/// </summary>
public sealed class AcademyYouthSafeguardingFieldEvaluator(
    ICurrentUser currentUser,
    IAcademyAssignmentScopeGuard assignmentScopeGuard
) : IContextualFieldRestrictionEvaluator
{
    private static readonly HashSet<string> SupportedResources = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "academy-athletes",
        "academy.athletes",
        "academy-groups",
        "academy.groups",
        "academy-enrollments",
        "academy.enrollments",
        "academy-trials",
        "academy.trials",
    };

    public bool CanEvaluate(FieldRestrictionContext context) =>
        !string.IsNullOrWhiteSpace(context.Resource)
        && SupportedResources.Contains(context.Resource);

    public async Task<IReadOnlySet<string>> GetRestrictedFieldsAsync(
        FieldRestrictionContext context,
        CancellationToken ct = default
    )
    {
        var tenantId = context.TenantId ?? currentUser.TenantId ?? Guid.Empty;
        if (tenantId == Guid.Empty || !currentUser.CanAccessTenant(tenantId))
        {
            return new HashSet<string>(
                YouthSafeguardingPolicy.SensitiveFields,
                StringComparer.OrdinalIgnoreCase
            );
        }

        var isAssignedCoach = false;
        if (context.SubjectId.HasValue && context.SubjectId.Value != Guid.Empty)
        {
            isAssignedCoach = await assignmentScopeGuard.IsAssignedCoachForAthleteAsync(
                tenantId,
                context.SubjectId.Value,
                ct
            );
        }

        var hasEmergencyCarePurpose =
            context.Attributes is not null
            && context.Attributes.TryGetValue("emergencyCarePurpose", out var careFlag)
            && string.Equals(careFlag, "true", StringComparison.OrdinalIgnoreCase);

        var safeguardingContext = new YouthSafeguardingContext(
            User: currentUser,
            TargetTenantId: tenantId,
            TargetAthleteId: context.SubjectId ?? Guid.Empty,
            IsAssignedCoachForSession: isAssignedCoach,
            HasEmergencyCarePurpose: hasEmergencyCarePurpose,
            HasAuditedPlatformOverride: false
        );

        return YouthSafeguardingPolicy.GetRestrictedFieldsForContext(safeguardingContext);
    }
}
