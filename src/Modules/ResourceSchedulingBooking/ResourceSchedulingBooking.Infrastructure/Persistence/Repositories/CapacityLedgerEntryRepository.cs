using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.CapacityLedgerEntry;

/// <summary>CapacityLedgerEntry repository implementation. Append-only.</summary>
public class CapacityLedgerEntryRepository : Repository<Entity, Guid>, ICapacityLedgerEntryRepository
{
    public CapacityLedgerEntryRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }
}
