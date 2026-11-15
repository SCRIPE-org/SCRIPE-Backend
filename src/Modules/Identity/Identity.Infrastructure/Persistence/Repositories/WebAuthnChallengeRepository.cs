using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Web Authn Challenge Repository component within the identity, billing, or system layers.
/// </summary>
public class WebAuthnChallengeRepository
    : Repository<WebAuthnChallenge, Guid>,
        IWebAuthnChallengeRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="WebAuthnChallengeRepository"/>.
    /// </summary>
    public WebAuthnChallengeRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<WebAuthnChallenge?> GetValidChallengeAsync(
        Guid? adminId,
        string ceremonyType,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(c =>
                c.AdminId == adminId
                && c.CeremonyType == ceremonyType
                && !c.IsUsed
                && c.ExpiresAt > DateTime.UtcNow
            )
            .OrderByDescending(c => c.ExpiresAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<WebAuthnChallenge?> GetByChallengeAsync(
        string challengeBase64,
        string ceremonyType,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(c =>
                c.Challenge == challengeBase64
                && c.CeremonyType == ceremonyType
                && !c.IsUsed
                && c.ExpiresAt > DateTime.UtcNow
            )
            .OrderByDescending(c => c.ExpiresAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task MarkAsUsedAsync(Guid challengeId, CancellationToken ct = default)
    {
        var challenge = await GetByIdAsync(challengeId, ct);
        if (challenge != null)
        {
            challenge.IsUsed = true;
        }
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredAsync(CancellationToken ct = default)
    {
        var expired = await AsQueryable()
            .Where(c => c.ExpiresAt < DateTime.UtcNow || c.IsUsed)
            .ToListAsync(ct);

        DeleteRange(expired);
        return expired.Count;
    }
}
