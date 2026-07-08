using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

public interface ISentSmsLogRepository : IRepository<SentSmsLog, Guid>
{
}
