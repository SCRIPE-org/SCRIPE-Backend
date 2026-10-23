namespace Core.Application.Abstractions;

/// <summary>
/// Generates formatted, auto-incrementing business sequences (e.g., "INV-{YYYY}-{0000}").
/// </summary>
public interface ISequenceGenerator
{
    /// <summary>
    /// Generates the next formatted sequence string for the given sequence key and pattern.
    /// Supported tokens: {YYYY}, {YY}, {MM}, {DD}, and any zero-padded counter token such as {0000}.
    /// </summary>
    Task<string> NextAsync(string sequenceKey, string pattern, CancellationToken ct = default);
}
