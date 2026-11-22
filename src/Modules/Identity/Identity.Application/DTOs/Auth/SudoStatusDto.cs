namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Current session-bound Sudo elevation state, eligible verification factors, and mandatory factor policy.
/// </summary>
public sealed record SudoStatusDto(
    bool IsActive,
    DateTime? ExpiresAtUtc,
    string? MethodUsed,
    IReadOnlyList<string> AvailableMethods,
    string MandatoryFactorPolicy,
    int? RemainingSeconds,
    bool AllowsPasswordFallback = false
);
