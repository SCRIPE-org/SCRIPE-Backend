using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Application.Abstractions;

namespace ResourceSchedulingBooking.Infrastructure.Persistence;

/// <summary>
      /// ResourceSchedulingBooking-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap ResourceSchedulingBookingDbContext.
      /// </summary>
public sealed class ResourceSchedulingBookingUnitOfWork : UnitOfWork, IResourceSchedulingBookingUnitOfWork
{
public ResourceSchedulingBookingUnitOfWork(ResourceSchedulingBookingDbContext context) : base(context)
{
}
}