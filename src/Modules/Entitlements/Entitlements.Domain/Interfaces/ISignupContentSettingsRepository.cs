using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for the singleton SignupContentSettings row.
/// </summary>
public interface ISignupContentSettingsRepository : IRepository<SignupContentSettings, Guid>
{
    /// <summary>Get the singleton settings row (Key = "default"). Returns null if not seeded yet.</summary>
    Task<SignupContentSettings?> GetDefaultAsync(CancellationToken ct = default);

    /// <summary>Upsert the singleton row — inserts if absent, updates if present.</summary>
    Task UpsertAsync(string contentMode, CancellationToken ct = default);
}
