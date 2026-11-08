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
