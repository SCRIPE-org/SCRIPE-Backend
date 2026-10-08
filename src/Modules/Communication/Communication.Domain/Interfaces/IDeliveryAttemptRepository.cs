using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the IDeliveryAttemptRepository type.
/// </summary>
public interface IDeliveryAttemptRepository : IRepository<DeliveryAttempt, Guid>
{
}
