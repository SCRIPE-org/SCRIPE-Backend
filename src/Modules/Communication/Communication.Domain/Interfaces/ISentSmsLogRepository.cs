using Communication.Domain.Entities;
using Core.Domain.Abstractions;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the ISentSmsLogRepository type.
/// </summary>
public interface ISentSmsLogRepository : IRepository<SentSmsLog, Guid> { }
