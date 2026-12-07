using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for QR cross-device login sessions.
/// </summary>
/// <remarks>
/// Every method bypasses the ambient tenant query filter (<c>IgnoreQueryFilters</c>): the desktop poll
/// is anonymous (no tenant context, the filter would collapse to <c>TenantId IS NULL</c> and hide every
/// tenant session) and the approver may be tenant-scoped. Tenant isolation is therefore enforced
/// explicitly by the handlers (<c>session.TenantId == approver.TenantId</c>). Soft-deleted rows are
/// always excluded, and every state transition is a single conditional UPDATE so concurrent callers
/// can never both win.
/// </remarks>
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
        if (string.IsNullOrWhiteSpace(sessionToken))
            return null;

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "QrLoginSessionRepository.GetBySessionToken"
        );
        var now = DateTime.UtcNow;
        return await AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(s => s.SessionToken == sessionToken && s.ExpiresAt > now, ct);
    }

    /// <inheritdoc />
    public async Task<bool> TryUpdateStatusAsync(
        Guid sessionId,
        QrSessionStatus expectedCurrentStatus,
        QrSessionStatus newStatus,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "QrLoginSessionRepository.TryUpdateStatus"
        );
        var now = DateTime.UtcNow;

        // Terminal states never keep session-bound secrets (legacy rows may still carry some).
        var changed = await DbSet
            .IgnoreQueryFilters()
            .Where(s => s.Id == sessionId && !s.IsDeleted && s.Status == expectedCurrentStatus)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(s => s.Status, newStatus)
                        .SetProperty(s => s.AccessToken, (string?)null)
                        .SetProperty(s => s.RefreshTokenValue, (string?)null)
                        .SetProperty(s => s.ModifiedAt, now),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task<bool> TryApproveAsync(
        Guid sessionId,
        Guid approvedByAdminId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "QrLoginSessionRepository.TryApprove"
        );
        var now = DateTime.UtcNow;

        var changed = await DbSet
            .IgnoreQueryFilters()
            .Where(s =>
                s.Id == sessionId
                && !s.IsDeleted
                && s.ExpiresAt > now
                && (s.Status == QrSessionStatus.Pending || s.Status == QrSessionStatus.Scanned)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(s => s.Status, QrSessionStatus.Approved)
                        .SetProperty(s => s.ApprovedByAdminId, (Guid?)approvedByAdminId)
                        .SetProperty(s => s.ApprovedAt, (DateTime?)now)
                        .SetProperty(s => s.ModifiedAt, now),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredSessionsAsync(CancellationToken ct = default)
    {
        // IgnoreQueryFilters: runs from a background job with no HttpContext, so the tenant
        // global filter would otherwise only match TenantId == null sessions, leaving every
        // real tenant's expired QR sessions undeleted. This cleanup is system-wide by design.
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "QrLoginSessionRepository.DeleteExpiredSessions"
        );
        var expired = await AsQueryableIgnoreFilters()
            .Where(s => s.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(ct);

        // Defensive wipe: sessions no longer hold tokens, but pre-existing rows might.
        foreach (var session in expired)
        {
            session.AccessToken = null;
            session.RefreshTokenValue = null;
        }

        DeleteRange(expired);
        return expired.Count;
    }

    /// <inheritdoc />
    public async Task<QrLoginSession?> GetByIdWithStatusAsync(
        Guid sessionId,
        CancellationToken ct = default
    )
    {
        // Read-only. Expired rows are intentionally returned so the poller can report "expired";
        // the handler never hands out anything for them.
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "QrLoginSessionRepository.GetByIdWithStatus"
        );
        return await AsNoTrackingIgnoreFilters().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
    }
}
