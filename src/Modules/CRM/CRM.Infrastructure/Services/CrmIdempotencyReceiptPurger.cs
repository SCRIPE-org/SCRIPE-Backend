using Core.Application.Idempotency;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Schema-isolated idempotency receipt purger for the CRM module.
/// Registered via Inversion of Control to allow background cleanup without Core referencing CRMDbContext.
/// </summary>
public sealed class CrmIdempotencyReceiptPurger : IIdempotencyReceiptPurger
{
    private readonly CRMDbContext _dbContext;
    private readonly ILogger<CrmIdempotencyReceiptPurger> _logger;

    public string ModuleName => "CRM";

    public CrmIdempotencyReceiptPurger(
        CRMDbContext dbContext,
        ILogger<CrmIdempotencyReceiptPurger> logger
    )
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<int> PurgeExpiredReceiptsAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        var expired = await _dbContext
            .IdempotencyReceipts.Where(r => r.CreatedAt < cutoffUtc || r.ExpiresAtUtc < cutoffUtc)
            .ToListAsync(ct);

        if (expired.Count == 0)
            return 0;

        _dbContext.IdempotencyReceipts.RemoveRange(expired);
        var rows = await _dbContext.SaveChangesAsync(ct);
        _logger.LogInformation(
            "[CRM] Purged {Count} expired idempotency receipts older than {CutoffUtc}.",
            rows,
            cutoffUtc
        );
        return rows;
    }
}
