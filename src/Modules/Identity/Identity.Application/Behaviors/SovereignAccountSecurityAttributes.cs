namespace Identity.Application.Behaviors;

/// <summary>
/// Marks a command as requiring an active 15-minute Biometric / TOTP Sudo session.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RequireSudoVerificationAttribute : Attribute
{
    /// <summary>Default Sudo verification window in minutes (15 minutes).</summary>
    public int MaxAgeMinutes { get; init; } = 15;
}

/// <summary>
/// Marks a command as supporting time-bounded Acting-As / Vacation Delegation within the specified scope.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowDelegatedExecutionAttribute : Attribute
{
    /// <summary>Required delegation scope code (e.g. "approvals.sign", "rosters.manage").</summary>
    public string RequiredScope { get; }

    public AllowDelegatedExecutionAttribute(string requiredScope)
    {
        RequiredScope = requiredScope;
    }
}

/// <summary>
/// Marks a command as restricted when Zero-Trust Away-Match Travel Shield is active.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RespectTravelShieldAttribute : Attribute;
