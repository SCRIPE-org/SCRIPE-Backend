using System.Collections.Concurrent;
using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

/// <summary>
/// Thread-safe in-memory store for immutable <see cref="OperationConnectionPin"/> entries.
/// </summary>
public sealed class InMemoryOperationConnectionPinStore : IOperationConnectionPinStore
{
    private readonly ConcurrentDictionary<(Guid TenantId, string Key), OperationConnectionPin> _pins =
        new();

    /// <inheritdoc />
    public Task<OperationConnectionPin?> GetAsync(
        Guid tenantId,
        string operationPinKey,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(operationPinKey))
            return Task.FromResult<OperationConnectionPin?>(null);

        _pins.TryGetValue((tenantId, operationPinKey.Trim()), out var pin);
        return Task.FromResult<OperationConnectionPin?>(pin);
    }

    /// <inheritdoc />
    public Task<OperationConnectionPin> PinIfAbsentAsync(
        OperationConnectionPin pin,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(pin);
        if (pin.TenantId == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.", nameof(pin));
        if (string.IsNullOrWhiteSpace(pin.OperationPinKey))
            throw new ArgumentException("OperationPinKey cannot be empty.", nameof(pin));

        var normalizedKey = pin.OperationPinKey.Trim();
        var normalizedPin = pin with { OperationPinKey = normalizedKey };
        var stored = _pins.GetOrAdd((pin.TenantId, normalizedKey), normalizedPin);
        return Task.FromResult(stored);
    }
}
