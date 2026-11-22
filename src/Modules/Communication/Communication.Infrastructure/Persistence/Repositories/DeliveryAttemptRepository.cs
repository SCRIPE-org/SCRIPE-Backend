using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Infrastructure.Persistence;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the DeliveryAttemptRepository type.
/// </summary>
public class DeliveryAttemptRepository
    : Repository<DeliveryAttempt, Guid>,
        IDeliveryAttemptRepository
{
    public DeliveryAttemptRepository(CommunicationDbContext context)
        : base(context) { }
}
