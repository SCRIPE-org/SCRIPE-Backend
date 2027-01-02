using System.Collections.Concurrent;
using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

/// <summary>
/// Thread-safe bounded in-memory store recording quarantined connection resolution events.
/// </summary>
public sealed class InMemoryConnectionQuarantineStore : IConnectionQuarantineStore
{
    private const int MaxEntriesPerTenant = 500;
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<ConnectionQuarantineEntry>> _entries =
        new();

    /// <inheritdoc />
    public Task RecordAsync(ConnectionQuarantineEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var queue = _entries.GetOrAdd(
            entry.TenantId,
            static _ => new ConcurrentQueue<ConnectionQuarantineEntry>()
        );
        queue.Enqueue(entry);
        while (queue.Count > MaxEntriesPerTenant && queue.TryDequeue(out _)) { }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ConnectionQuarantineEntry>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (!_entries.TryGetValue(tenantId, out var queue))
            return Task.FromResult<IReadOnlyList<ConnectionQuarantineEntry>>([]);

        return Task.FromResult<IReadOnlyList<ConnectionQuarantineEntry>>(queue.ToArray());
    }
}
