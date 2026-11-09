using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for signup welcome-screen customer logos.
/// </summary>
public interface ISignupCustomerLogoRepository : IRepository<SignupCustomerLogo, Guid>
{
    /// <summary>Find a customer logo by its stable Key slug. Returns null if not found.</summary>
    Task<SignupCustomerLogo?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Get active customer logos ordered by SortOrder.
    /// When <paramref name="realDataOnly"/> is true (Live mode), only logos flagged IsRealData are returned.
    /// </summary>
    Task<IReadOnlyList<SignupCustomerLogo>> GetActiveAsync(
        bool realDataOnly,
        CancellationToken ct = default
    );
}
