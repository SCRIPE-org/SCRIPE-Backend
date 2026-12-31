namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Records quarantined ambiguous or mismatched connection resolutions for operator review.
/// </summary>
public interface IConnectionQuarantineStore
{
    /// <summary>Appends a secret-free quarantine record.</summary>
    Task RecordAsync(ConnectionQuarantineEntry entry, CancellationToken ct = default);

    /// <summary>Lists recorded quarantine entries for <paramref name="tenantId"/>.</summary>
    Task<IReadOnlyList<ConnectionQuarantineEntry>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
