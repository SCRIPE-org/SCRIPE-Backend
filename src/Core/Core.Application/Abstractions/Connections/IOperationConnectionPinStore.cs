namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Store for immutable operation-to-connection pins so historical retries, refunds, and
/// reconciliations never re-route to newer tenant defaults.
/// </summary>
public interface IOperationConnectionPinStore
{
    /// <summary>Retrieves an existing pin for <paramref name="tenantId"/> and <paramref name="operationPinKey"/>.</summary>
    Task<OperationConnectionPin?> GetAsync(
        Guid tenantId,
        string operationPinKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically persists <paramref name="pin"/> if absent, or returns the existing pin without
    /// modifying the original binding.
    /// </summary>
    Task<OperationConnectionPin> PinIfAbsentAsync(
        OperationConnectionPin pin,
        CancellationToken ct = default
    );
}
