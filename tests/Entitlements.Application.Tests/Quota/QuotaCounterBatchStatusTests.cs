using System.Data.Common;
using Core.Application.Abstractions;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests.Quota;

public sealed class QuotaCounterBatchStatusTests
{
    private sealed class CountingCommandInterceptor : DbCommandInterceptor
    {
        public int ExecutedCount { get; private set; }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            ExecutedCount++;
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            ExecutedCount++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task GetQuotaStatusesAsync_ExecutesSingleSqlQuery_WithPoolAndChunkedOracleSafety()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var poolRootId = Guid.NewGuid();

        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.Admin,
            used: 3,
            reserved: 1,
            max: 10
        );
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.CustomerAccount,
            used: 15,
            reserved: 0,
            max: 100
        );
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            used: 50,
            reserved: 5,
            max: 500
        );
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.Reservation,
            used: 12,
            reserved: 0,
            max: 200,
            poolRootTenantId: poolRootId
        );
        await harness.SeedCounterAsync(
            poolRootId,
            QuotaResourceTypes.Reservation,
            used: 168,
            reserved: 10,
            max: 200,
            poolRootTenantId: poolRootId,
            poolMax: 200
        );

        var interceptor = new CountingCommandInterceptor();
        await using var ctx = harness.CreateContext(tenantId, interceptor);
        var repo = harness.CreateRepository(ctx);

        var resourceTypes = new[]
        {
            QuotaResourceTypes.Admin,
            QuotaResourceTypes.CustomerAccount,
            QuotaResourceTypes.Role,
            QuotaResourceTypes.ApiKey,
            QuotaResourceTypes.Reservation,
            QuotaResourceTypes.CrmLead,
        };

        var batched = await repo.GetQuotaStatusesAsync(
            tenantId,
            resourceTypes,
            CancellationToken.None
        );

        Assert.NotNull(batched);
        // Only 3 SQL queries for 6 resource types (1 tenant IN batch + 2 pool lookups), down from 8 sequential queries
        Assert.Equal(3, interceptor.ExecutedCount);

        Assert.True(batched![QuotaResourceTypes.Admin].IsEnforced);
        Assert.Equal(
            4,
            batched[QuotaResourceTypes.Admin].Used + batched[QuotaResourceTypes.Admin].Reserved
        );
        Assert.Equal(6, batched[QuotaResourceTypes.Admin].RemainingSlots);

        Assert.False(batched[QuotaResourceTypes.Role].IsEnforced);
        Assert.Equal(-1, batched[QuotaResourceTypes.Role].MaxLimit);

        // Pooled resource takes min remaining across local (200-12=188) and pool total (200-(12+168+10)=10)
        Assert.Equal(10, batched[QuotaResourceTypes.Reservation].RemainingSlots);
        Assert.Equal(12, batched[QuotaResourceTypes.Reservation].Used);
        Assert.Equal(0, batched[QuotaResourceTypes.Reservation].Reserved);
        Assert.Equal(200, batched[QuotaResourceTypes.Reservation].PoolMax);
        Assert.Equal(190, batched[QuotaResourceTypes.Reservation].PoolUsage);

        // Verify parity against single-item QuotaCounterService
        var sp = Substitute.For<IServiceProvider>();
        var scope = Substitute.For<IServiceScope>();
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        sp.GetService(typeof(IServiceScopeFactory)).Returns(scopeFactory);
        scopeFactory.CreateScope().Returns(scope);
        scope.ServiceProvider.Returns(sp);
        sp.GetService(typeof(Entitlements.Domain.Interfaces.IQuotaCounterRepository)).Returns(repo);

        var service = new QuotaCounterService(sp, NullLogger<QuotaCounterService>.Instance);
        var svcMap = await service.GetQuotaStatusesByTenantAsync(
            tenantId,
            resourceTypes,
            CancellationToken.None
        );

        Assert.NotNull(svcMap);
        foreach (var rt in resourceTypes)
        {
            var single = await service.GetQuotaStatusAsync(tenantId, rt, CancellationToken.None);
            Assert.Equal(single.IsEnforced, svcMap![rt].IsEnforced);
            Assert.Equal(single.RemainingSlots, svcMap[rt].RemainingSlots);
            Assert.Equal(single.MaxLimit, svcMap[rt].MaxLimit);
        }
    }

    [Fact]
    public async Task GetQuotaStatusesAsync_Over1000ResourceTypes_ChunksSafelyAt500ForOracle()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var types = Enumerable.Range(0, 1050).Select(i => $"custom.resource.{i}").ToArray();
        await harness.SeedCounterAsync(tenantId, types[0], used: 2, reserved: 0, max: 5);
        await harness.SeedCounterAsync(tenantId, types[1049], used: 4, reserved: 0, max: 5);

        await using var ctx = harness.CreateContext(tenantId);
        var repo = harness.CreateRepository(ctx);

        var result = await repo.GetQuotaStatusesAsync(tenantId, types, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(1050, result!.Count);
        Assert.Equal(3, result[types[0]].RemainingSlots);
        Assert.Equal(1, result[types[1049]].RemainingSlots);
    }
}
