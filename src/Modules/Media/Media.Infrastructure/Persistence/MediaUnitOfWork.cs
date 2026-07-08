using Core.Infrastructure.Persistence;
using Media.Application.Abstractions;

namespace Media.Infrastructure.Persistence;

/// <summary>
      /// Media-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap MediaDbContext.
      /// </summary>
public sealed class MediaUnitOfWork : UnitOfWork, IMediaUnitOfWork
{
public MediaUnitOfWork(MediaDbContext context) : base(context)
{
}
}