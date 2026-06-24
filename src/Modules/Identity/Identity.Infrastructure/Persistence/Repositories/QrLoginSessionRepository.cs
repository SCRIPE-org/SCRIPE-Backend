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
    public QrLoginSessionRepository(IdentityDbContext context) : base(context) { }

    public async Task<QrLoginSession?> GetBySessionTokenAsync(
        string sessionToken,
        CancellationToken ct = default)
    {
        return await AsQueryable()
            .FirstOrDefaultAsync(s => s.SessionToken == sessionToken, ct);
    }

    public async Task<bool> TryUpdateStatusAsync(
        Guid sessionId,
        QrSessionStatus expectedCurrentStatus,
        QrSessionStatus newStatus,
        CancellationToken ct = default)
    {
        var session = await GetByIdAsync(sessionId, ct);
        if (session is null || session.Status != expectedCurrentStatus)
            return false;

        session.Status = newStatus;
        return true;
    }

    public async Task<int> DeleteExpiredSessionsAsync(CancellationToken ct = default)
    {
        var expired = await AsQueryable()
            .Where(s => s.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(ct);

        DeleteRange(expired);
        return expired.Count;
    }

    public async Task<QrLoginSession?> GetByIdWithStatusAsync(
        Guid sessionId,
        CancellationToken ct = default)
    {
        return await AsQueryable()
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);
    }
}
