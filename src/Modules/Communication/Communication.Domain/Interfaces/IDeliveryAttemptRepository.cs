using Communication.Domain.Entities;
using Core.Domain.Abstractions;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Represents the IDeliveryAttemptRepository type.
/// </summary>
public interface IDeliveryAttemptRepository : IRepository<DeliveryAttempt, Guid> { }
