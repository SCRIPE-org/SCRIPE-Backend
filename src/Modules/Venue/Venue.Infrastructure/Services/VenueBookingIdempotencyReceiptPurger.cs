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

    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <summary>
    /// Initializes a new instance of the <see cref="VenueBookingIdempotencyReceiptPurger"/> class.
    /// </summary>
    /// <param name="dbContext">The Venue module DbContext.</param>
    /// <param name="logger">Diagnostic logger.</param>
    public VenueBookingIdempotencyReceiptPurger(
        VenueDbContext dbContext,
        ILogger<VenueBookingIdempotencyReceiptPurger> logger
    )
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Deletes expired booking idempotency records created strictly before <paramref name="cutoffUtc"/>.
    /// </summary>
    /// <param name="cutoffUtc">Exclusive UTC timestamp cutoff for retention.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of purged receipt rows.</returns>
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
