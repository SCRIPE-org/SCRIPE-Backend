using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>Repository for reading and updating the singleton ConnectPlatformSettings.</summary>
/// <summary>
/// Represents the IConnectPlatformSettingsRepository type.
/// </summary>
public interface IConnectPlatformSettingsRepository
{
    /// <summary>
    /// Get the singleton platform settings record.
    /// Returns null only if the DB has never been seeded (should self-heal).
    /// </summary>
    Task<ConnectPlatformSettings?> GetAsync(CancellationToken ct = default);

    /// <summary>Mark the settings record as modified (EF tracks it).</summary>
    void Update(ConnectPlatformSettings settings);

    /// <summary>Add the singleton if it was somehow deleted (self-heal).</summary>
    Task AddAsync(ConnectPlatformSettings settings, CancellationToken ct = default);
}
