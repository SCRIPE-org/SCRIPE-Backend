using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Generates formatted, auto-incrementing business sequences (e.g., "INV-{YYYY}-{0000}").
/// </summary>
public interface ISequenceGenerator
{
    /// <summary>
    /// Generates the next formatted sequence string for the given sequence key and pattern using a yearly reset period.
    /// Supported tokens: {YYYY}, {YY}, {MM}, {DD}, and any zero-padded counter token such as {0000}.
    /// </summary>
    Task<string> NextAsync(string sequenceKey, string pattern, CancellationToken ct = default);

    /// <summary>
    /// Generates the next durable formatted sequence string scoped to <paramref name="tenantId"/> with the specified reset cadence.
    /// Supported tokens: {YYYY}, {YY}, {MM}, {DD}, and any zero-padded counter token such as {0000}.
    /// </summary>
    Task<string> NextAsync(
        Guid tenantId,
        string sequenceKey,
        string pattern,
        SequenceResetPeriod resetPeriod = SequenceResetPeriod.Yearly,
        CancellationToken ct = default
    ) => NextAsync($"{tenantId:N}:{sequenceKey}", pattern, ct);

    /// <summary>
    /// Ensures the persisted counter for <paramref name="tenantId"/> and <paramref name="sequenceKey"/> is at least
    /// <paramref name="minValue"/> so newly seeded or migrated records never collide with the next generated sequence.
    /// </summary>
    Task EnsureFloorAsync(
        Guid tenantId,
        string sequenceKey,
        long minValue,
        SequenceResetPeriod resetPeriod = SequenceResetPeriod.None,
        CancellationToken ct = default
    ) => Task.CompletedTask;
}
