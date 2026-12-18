using Core.Infrastructure.Outbox;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// Standing lead quota counting and Outbox/Inbox settlement tracking for <see cref="CrmLeadRepository"/>.
/// </summary>
public partial class CrmLeadRepository
{
    /// <inheritdoc />
    public async Task<int?> CountActiveNonConvertedForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _context
            .Leads.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(
                l => l.TenantId == tenantId && !l.IsDeleted && l.Status != LeadStatus.Converted,
                ct
            );
    }

    /// <inheritdoc />
    public Task<bool> HasQuotaSettlementCompletedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    ) =>
        _context
            .InboxMessages.AsNoTracking()
            .AnyAsync(m => m.EventId == eventId && m.HandlerName == handlerName, ct);

    /// <inheritdoc />
    public async Task MarkQuotaSettlementCompletedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    )
    {
        if (eventId == Guid.Empty)
            return;

        var now = DateTime.UtcNow;
        if (_context.Database.IsRelational())
        {
            await _context
                .OutboxMessages.Where(m => m.Id == eventId && m.ProcessedOn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.ProcessedOn, now), ct);
        }
        else
        {
            var outbox = await _context.OutboxMessages.FirstOrDefaultAsync(
                m => m.Id == eventId && m.ProcessedOn == null,
                ct
            );
            if (outbox is not null)
            {
                outbox.ProcessedOn = now;
            }
        }

        if (await HasQuotaSettlementCompletedAsync(eventId, handlerName, ct))
            return;

        _context.InboxMessages.Add(
            new InboxMessage
            {
                EventId = eventId,
                HandlerName = handlerName,
                ProcessedOn = now,
            }
        );

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Concurrent delivery already recorded the InboxMessage settlement marker.
        }
    }
}
