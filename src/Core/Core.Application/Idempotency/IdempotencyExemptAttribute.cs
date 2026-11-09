namespace Core.Application.Idempotency;

/// <summary>
/// Marks a CQRS command as exempt from idempotency deduplication (e.g. high-frequency append-only telemetry/audit).
/// The architectural justification reason is mandatory.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class IdempotencyExemptAttribute : Attribute
{
    public string Reason { get; }

    public IdempotencyExemptAttribute(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(
                "A non-empty architectural justification reason is mandatory.",
                nameof(reason)
            );

        Reason = reason;
    }
}
