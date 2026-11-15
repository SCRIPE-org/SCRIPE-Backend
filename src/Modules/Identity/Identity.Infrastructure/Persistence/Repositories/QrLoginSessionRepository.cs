using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Qr Login Session Repository component within the identity, billing, or system layers.
/// </summary>
public class QrLoginSessionRepository : Repository<QrLoginSession, Guid>, IQrLoginSessionRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="QrLoginSessionRepository"/>.
    /// </summary>
    public QrLoginSessionRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<QrLoginSession?> GetBySessionTokenAsync(
        string sessionToken,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().FirstOrDefaultAsync(s => s.SessionToken == sessionToken, ct);
    }

    /// <inheritdoc />
    public async Task<bool> TryUpdateStatusAsync(
        Guid sessionId,
        QrSessionStatus expectedCurrentStatus,
        QrSessionStatus newStatus,
        CancellationToken ct = default
    )
    {
        var session = await GetByIdAsync(sessionId, ct);
        if (session is null || session.Status != expectedCurrentStatus)
            return false;

        session.Status = newStatus;
        return true;
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredSessionsAsync(CancellationToken ct = default)
    {
        // IgnoreQueryFilters: runs from a background job with no HttpContext, so the tenant
        // global filter would otherwise only match TenantId == null sessions, leaving every
        // real tenant's expired QR sessions undeleted. This cleanup is system-wide by design.
        var expired = await AsQueryableIgnoreFilters()
            .Where(s => s.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(ct);

        DeleteRange(expired);
        return expired.Count;
    }

    /// <inheritdoc />
    public async Task<QrLoginSession?> GetByIdWithStatusAsync(
        Guid sessionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
    }
}
