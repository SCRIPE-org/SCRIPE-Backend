namespace Core.Application.Abstractions;

/// <summary>
/// Outcome of authenticating a bearer <c>scr_pat_...</c> Personal Access Token.
/// </summary>
public sealed record PersonalAccessTokenValidationResult(
    bool IsValid,
    string? FailureReason = null,
    Guid AdminId = default,
    Guid PatId = default,
    string Username = "",
    Guid? TenantId = null,
    string? HierarchyPath = null,
    IReadOnlyList<string>? EffectivePermissions = null
)
{
    /// <summary>Creates an authentication failure result.</summary>
    public static PersonalAccessTokenValidationResult Fail(string reason) =>
        new(false, FailureReason: reason);
}
