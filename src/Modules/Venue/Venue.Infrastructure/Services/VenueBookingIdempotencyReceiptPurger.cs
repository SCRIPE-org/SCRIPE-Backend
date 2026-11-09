using Core.Application.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Services;

/// <summary>
/// Schema-isolated idempotency receipt purger for the Venue module.
/// Registered via Inversion of Control to allow background cleanup without Core referencing VenueDbContext.
/// </summary>
public sealed class VenueBookingIdempotencyReceiptPurger : IIdempotencyReceiptPurger
{
    private readonly VenueDbContext _dbContext;
    private readonly ILogger<VenueBookingIdempotencyReceiptPurger> _logger;

    public string ModuleName => "Venue";

    public VenueBookingIdempotencyReceiptPurger(
        VenueDbContext dbContext,
        ILogger<VenueBookingIdempotencyReceiptPurger> logger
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
            .BookingIdempotencyRecords.Where(r => r.CreatedAt < cutoffUtc)
            .ToListAsync(ct);

        if (expired.Count == 0)
            return 0;

        _dbContext.BookingIdempotencyRecords.RemoveRange(expired);
        var rows = await _dbContext.SaveChangesAsync(ct);
        _logger.LogInformation(
            "[Venue] Purged {Count} expired booking idempotency records older than {CutoffUtc}.",
            rows,
            cutoffUtc
        );
        return rows;
    }
}
