namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Outcome of deterministic multi-account or historical pinned connection resolution.
/// </summary>
public sealed record ConnectionResolutionResult(
    ConnectionBindingResolutionStatus Status,
    ConnectionResolutionTier? Tier = null,
    ConnectionBindingDescriptor? Binding = null,
    OperationConnectionPin? OperationPin = null,
    ConnectionQuarantineEntry? QuarantineEntry = null,
    string? DiagnosticCode = null
)
{
    /// <summary>Returns <see langword="true"/> when a single deterministic binding was resolved.</summary>
    public bool IsResolved =>
        Status == ConnectionBindingResolutionStatus.Resolved && Binding is not null;
}
