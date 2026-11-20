namespace Identity.Application.Abstractions;

/// <summary>
/// Result of a server-side DNS verification attempt.
/// </summary>
public sealed record DnsVerificationResult(
    bool IsVerified,
    bool TxtRecordFound,
    bool CnameRecordFound,
    string? ResolvedValue,
    string? FailureReason
);
