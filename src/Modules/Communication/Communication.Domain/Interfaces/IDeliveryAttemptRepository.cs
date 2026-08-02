using Core.Domain.Abstractions;
using Communication.Domain.Entities;

namespace Communication.Domain.Interfaces;

public interface IDeliveryAttemptRepository : IRepository<DeliveryAttempt, Guid>
{
}
