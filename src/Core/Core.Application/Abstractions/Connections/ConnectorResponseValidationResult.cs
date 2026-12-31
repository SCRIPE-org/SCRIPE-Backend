namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Outcome of structural, size, and account-binding validation on an untrusted provider response.
/// </summary>
public sealed record ConnectorResponseValidationResult(
    bool IsValid,
    string? RejectionCode,
    int PayloadByteCount
);
