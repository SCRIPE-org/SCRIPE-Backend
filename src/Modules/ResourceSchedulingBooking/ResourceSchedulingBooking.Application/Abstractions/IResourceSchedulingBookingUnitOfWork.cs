using Core.Domain.Abstractions;

namespace ResourceSchedulingBooking.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that ResourceSchedulingBooking module handlers strictly commit transactions to the ResourceSchedulingBookingDbContext.
      /// </summary>
public interface IResourceSchedulingBookingUnitOfWork : IUnitOfWork
{
}