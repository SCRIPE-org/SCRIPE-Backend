namespace Core.Application.Abstractions;

/// <summary>
/// Checks whether a specific row of one or more registered entity-type keys
/// (see <see cref="IEntityTypeRegistry"/>) actually exists. Each owning module
/// implements this for its own entity types and registers it as a scoped DI
/// service (it needs a live DbContext, unlike the startup-time singleton type
/// registry), so the shared <see cref="IEntityExistenceRegistry"/> can dispatch
/// to the right module's checker per request.
/// </summary>
public interface IEntityExistenceChecker
{
    /// <summary>The entity-type key(s) this checker can answer for. Must match keys registered via <see cref="IEntityTypeCatalog"/>.</summary>
    IReadOnlyList<string> HandledKeys { get; }

    /// <summary>
    /// True if a row of the given type/id exists. When <paramref name="tenantId"/> is
    /// provided, also requires the row to belong to that tenant (checker-defined
    /// whether a tenant-less/global row counts as a match).
    /// </summary>
    Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct);
}

/// <summary>
/// Dispatches existence checks to the right module's <see cref="IEntityExistenceChecker"/>
/// by entity-type key. Resolved per-request (scoped) since checking needs live data
/// access, unlike <see cref="IEntityTypeRegistry"/>'s startup-time key lookup.
/// Callers should validate the key itself via <see cref="IEntityTypeRegistry.IsRegistered"/>
/// first — this returns false (not an error) for an unknown key or a registered key with
/// no checker wired up yet, so a caller can choose to fail open/closed as its own policy.
/// </summary>
public interface IEntityExistenceRegistry
{
    Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct);
}
