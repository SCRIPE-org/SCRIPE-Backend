using Core.Infrastructure.Persistence;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the SentSmsLogRepository type.
/// </summary>
public class SentSmsLogRepository : Repository<SentSmsLog, Guid>, ISentSmsLogRepository
{
    public SentSmsLogRepository(CommunicationDbContext context) : base(context)
    {
    }
}
