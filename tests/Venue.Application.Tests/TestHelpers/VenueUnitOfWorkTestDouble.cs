using Core.Application.Common;
using NSubstitute;
using Venue.Application.Abstractions;

namespace Venue.Application.Tests;

/// <summary>
/// Configures NSubstitute doubles of <see cref="IVenueUnitOfWork"/> so
/// <see cref="Core.Domain.Abstractions.IUnitOfWork.ExecuteInTransactionAsync{T}(Func{CancellationToken, Task{T}}, CancellationToken)"/>
/// delegates through <c>BeginTransactionAsync</c>, <c>CommitTransactionAsync</c>, and
/// <c>RollbackTransactionAsync</c> matching <c>UnitOfWork</c>'s transactional contract.
/// </summary>
internal static class VenueUnitOfWorkTestDouble
{
    public static IVenueUnitOfWork ConfigureExecuteInTransaction<TResult>(
        this IVenueUnitOfWork uow
    )
    {
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<TResult>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                var operation = call.Arg<Func<CancellationToken, Task<TResult>>>();
                var ct = call.Arg<CancellationToken>();
                await uow.BeginTransactionAsync(ct);
                try
                {
                    var result = await operation(ct);
                    if (result is Result r && !r.IsSuccess)
                    {
                        await uow.RollbackTransactionAsync(ct);
                        return result;
                    }

                    await uow.CommitTransactionAsync(ct);
                    return result;
                }
                catch
                {
                    await uow.RollbackTransactionAsync(ct);
                    throw;
                }
            });

        return uow;
    }
}
