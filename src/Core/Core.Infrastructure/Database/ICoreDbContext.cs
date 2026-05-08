using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Core.Infrastructure.Database;

public interface ICoreDbContext
{
    DbSet<OutboxMessage> OutboxMessages { get; set; }
    DbSet<InboxMessage> InboxMessages { get; set; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
