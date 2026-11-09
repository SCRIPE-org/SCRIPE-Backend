namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>
/// Result metrics from executing the platform option set seeding operation.
/// </summary>
/// <param name="StableKey">The unique key identifying the option set.</param>
/// <param name="SetCreated">True if the option set root entity was created.</param>
/// <param name="VersionCreated">True if a new published version was created.</param>
/// <param name="Inserted">Count of newly added option items.</param>
/// <param name="Updated">Count of updated existing option items.</param>
/// <param name="Deactivated">Count of deactivated withdrawn option items.</param>
/// <param name="Unchanged">Count of items that matched the catalog without changes.</param>
/// <summary>
/// Represents the PlatformOptionSetSeedResult type.
/// </summary>
public sealed record PlatformOptionSetSeedResult(
    string StableKey,
    bool SetCreated,
    bool VersionCreated,
    int Inserted,
    int Updated,
    int Deactivated,
    int Unchanged
)
{
    /// <summary>True when the database already matched the vendored revision exactly.</summary>
    public bool IsNoOp =>
        !SetCreated && !VersionCreated && Inserted == 0 && Updated == 0 && Deactivated == 0;
}
