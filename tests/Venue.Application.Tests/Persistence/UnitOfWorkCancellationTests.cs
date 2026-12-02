using System.Data.Common;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>Verifies cancellation does not interrupt transactional cleanup in the shared unit of work.</summary>
public sealed class UnitOfWorkCancellationTests
{
    [Fact]
    public async Task Rollback_completes_and_notifies_interceptors_after_request_cancellation()
    {
        await using var database = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "rollback after request cancellation",
        };
        var rollbackObserver = new RollbackObserver();

        await using (var context = database.CreateContext(tenantId, rollbackObserver))
        {
            using var unitOfWork = new UnitOfWork(context);
            await unitOfWork.BeginTransactionAsync();
            context.SchedulableResources.Add(resource);
            await unitOfWork.SaveChangesAsync();

            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await unitOfWork.RollbackTransactionAsync(cancellation.Token);

            Assert.Equal(1, rollbackObserver.RollbackCount);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.False(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(entity => entity.Id == resource.Id)
        );
    }

    [Fact]
    public async Task ExecuteInTransaction_rolls_back_when_the_operation_cancels_its_request()
    {
        await using var database = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "transaction wrapper cancellation rollback",
        };
        var rollbackObserver = new RollbackObserver();

        await using (var context = database.CreateContext(tenantId, rollbackObserver))
        {
            using var unitOfWork = new UnitOfWork(context);
            using var cancellation = new CancellationTokenSource();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                unitOfWork.ExecuteInTransactionAsync(
                    async token =>
                    {
                        context.SchedulableResources.Add(resource);
                        await unitOfWork.SaveChangesAsync(token);
                        cancellation.Cancel();
                        throw new OperationCanceledException(cancellation.Token);
                    },
                    cancellation.Token
                )
            );

            Assert.Equal(1, rollbackObserver.RollbackCount);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.False(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(entity => entity.Id == resource.Id)
        );
    }

    [Fact]
    public async Task Commit_failure_rolls_back_and_notifies_interceptors_before_clearing_transaction()
    {
        await using var database = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "commit failure rollback cleanup",
        };
        var rollbackObserver = new RollbackObserver();
        using var cancellation = new CancellationTokenSource();

        await using (
            var context = database.CreateContext(
                tenantId,
                rollbackObserver,
                new CancelFirstSaveInterceptor(cancellation)
            )
        )
        {
            using var unitOfWork = new UnitOfWork(context);
            await unitOfWork.BeginTransactionAsync();
            context.SchedulableResources.Add(resource);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                unitOfWork.CommitTransactionAsync(cancellation.Token)
            );

            Assert.Equal(1, rollbackObserver.RollbackCount);
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.False(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(entity => entity.Id == resource.Id)
        );
    }

    private sealed class RollbackObserver : DbTransactionInterceptor
    {
        public int RollbackCount { get; private set; }

        public override Task TransactionRolledBackAsync(
            DbTransaction transaction,
            TransactionEndEventData eventData,
            CancellationToken cancellationToken = default
        )
        {
            RollbackCount++;
            return base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
        }
    }

    private sealed class CancelFirstSaveInterceptor(CancellationTokenSource cancellation)
        : SaveChangesInterceptor
    {
        private int _failed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Exchange(ref _failed, 1) == 0)
            {
                cancellation.Cancel();
                throw new OperationCanceledException(cancellation.Token);
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
