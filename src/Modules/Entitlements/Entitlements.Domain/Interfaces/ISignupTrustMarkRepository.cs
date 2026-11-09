using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for signup welcome-screen trust marks (compliance / award / metric badges).
/// </summary>
public interface ISignupTrustMarkRepository : IRepository<SignupTrustMark, Guid>
{
    /// <summary>Find a trust mark by its stable Key slug. Returns null if not found.</summary>
    Task<SignupTrustMark?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Get active trust marks ordered by SortOrder.
    /// When <paramref name="realDataOnly"/> is true (Live mode), only marks flagged IsRealData are returned.
    /// </summary>
    Task<IReadOnlyList<SignupTrustMark>> GetActiveAsync(
        bool realDataOnly,
        CancellationToken ct = default
    );
}
