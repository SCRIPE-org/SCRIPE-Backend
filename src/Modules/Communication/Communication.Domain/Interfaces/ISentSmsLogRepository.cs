using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the ISentSmsLogRepository type.
/// </summary>
public interface ISentSmsLogRepository : IRepository<SentSmsLog, Guid>
{
}
