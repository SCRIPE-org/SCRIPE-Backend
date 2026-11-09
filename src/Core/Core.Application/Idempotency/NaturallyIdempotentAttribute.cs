namespace Core.Application.Idempotency;

/// <summary>
/// Marks a CQRS command as naturally idempotent (safe to retry without deduplication receipts, e.g. HTTP DELETE).
/// The architectural justification reason is mandatory.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class NaturallyIdempotentAttribute : Attribute
{
    public string Reason { get; }

    public NaturallyIdempotentAttribute(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(
                "A non-empty architectural justification reason is mandatory.",
                nameof(reason)
            );

        Reason = reason;
    }
}
