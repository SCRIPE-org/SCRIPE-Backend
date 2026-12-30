namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of account activation.
/// </summary>
public sealed record ActivateAccountResult(
    bool Success,
    string? OperationalUsername = null,
    string? TenantName = null,
    string? ErrorMessage = null
);
