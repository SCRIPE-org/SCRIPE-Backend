using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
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
        using var _ = BeginPreAuth(nameof(GetValidChallengeAsync));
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
        using var _ = BeginPreAuth(nameof(GetByChallengeAsync));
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
        using var _ = BeginPreAuth(nameof(MarkAsUsedAsync));
        var challenge = await GetByIdAsync(challengeId, ct);
        if (challenge != null)
        {
            challenge.IsUsed = true;
        }
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredAsync(CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "WebAuthnChallengeRepository.DeleteExpiredAsync"
        );
        var expired = await AsQueryable()
            .Where(c => c.ExpiresAt < DateTime.UtcNow || c.IsUsed)
            .ToListAsync(ct);

        DeleteRange(expired);
        return expired.Count;
    }

    private static readonly SemaphoreSlim InMemoryConsumeGate = new(1, 1);

    /// <inheritdoc />
    public async Task<WebAuthnChallenge?> ConsumeAtomicallyAsync(
        string challengeBase64,
        string ceremonyType,
        Guid? adminId,
        string? origin,
        string? challengeToken = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(ConsumeAtomicallyAsync));
        var now = DateTime.UtcNow;
        var normalizedOrigin = string.IsNullOrWhiteSpace(origin)
            ? null
            : origin.Trim().TrimEnd('/').ToLowerInvariant();

        if (Context.Database.IsRelational())
        {
            var candidate = await BuildCandidateQuery(
                    challengeBase64,
                    ceremonyType,
                    adminId,
                    normalizedOrigin,
                    challengeToken,
                    now,
                    asNoTracking: true
                )
                .FirstOrDefaultAsync(ct);

            if (candidate is null)
                return null;

            var affected = await DbSet
                .Where(c => c.Id == candidate.Id && !c.IsUsed && c.ExpiresAt > now)
                .ExecuteUpdateAsync(
                    setters =>
                        setters
                            .SetProperty(c => c.IsUsed, true)
                            .SetProperty(c => c.ModifiedAt, now),
                    ct
                );

            return affected == 1 ? candidate : null;
        }

        // Non-relational fallback (EF InMemory provider): serialize lookup + mark-used atomically
        await InMemoryConsumeGate.WaitAsync(ct);
        try
        {
            var tracked = await BuildCandidateQuery(
                    challengeBase64,
                    ceremonyType,
                    adminId,
                    normalizedOrigin,
                    challengeToken,
                    now,
                    asNoTracking: false
                )
                .FirstOrDefaultAsync(ct);

            if (tracked is null)
                return null;

            tracked.IsUsed = true;
            tracked.ModifiedAt = now;
            await Context.SaveChangesAsync(ct);
            return tracked;
        }
        finally
        {
            InMemoryConsumeGate.Release();
        }
    }

    private IQueryable<WebAuthnChallenge> BuildCandidateQuery(
        string challengeBase64,
        string ceremonyType,
        Guid? adminId,
        string? normalizedOrigin,
        string? challengeToken,
        DateTime now,
        bool asNoTracking
    )
    {
        IQueryable<WebAuthnChallenge> query = asNoTracking ? DbSet.AsNoTracking() : DbSet;
        query = query.Where(c =>
            c.Challenge == challengeBase64
            && c.CeremonyType == ceremonyType
            && !c.IsUsed
            && c.ExpiresAt > now
        );

        if (adminId.HasValue)
        {
            query = query.Where(c => c.AdminId == adminId.Value);
        }

        if (normalizedOrigin is not null)
            query = query.Where(c => c.Origin == null || c.Origin == normalizedOrigin);

        if (!string.IsNullOrWhiteSpace(challengeToken))
        {
            var normalizedToken = challengeToken.Trim();
            query = query.Where(c => c.ChallengeToken == normalizedToken);
        }
        else
        {
            query = query.Where(c => c.ChallengeToken == null || c.ChallengeToken == "");
        }

        return query.OrderByDescending(c => c.CreatedAt);
    }

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"WebAuthnChallengeRepository.{operation}"
        );
}
