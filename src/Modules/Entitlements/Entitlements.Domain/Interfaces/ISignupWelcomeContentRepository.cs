using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for the signup welcome screen content (a single active row).
/// </summary>
public interface ISignupWelcomeContentRepository : IRepository<SignupWelcomeContent, Guid>
{
    /// <summary>Get the welcome content row by its stable Key slug. Returns null if not found.</summary>
    Task<SignupWelcomeContent?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>Get the active welcome content row (first active by Key). Returns null if none.</summary>
    Task<SignupWelcomeContent?> GetActiveAsync(CancellationToken ct = default);
}
