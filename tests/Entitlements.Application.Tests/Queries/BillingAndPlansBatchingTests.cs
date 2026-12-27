using System.Data.Common;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlans;
using Entitlements.Application.Tests.Quota;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace Entitlements.Application.Tests.Queries;

public sealed class BillingAndPlansBatchingTests
{
    private sealed class SqlCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            Count++;
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task InvoiceRepository_GetPaidCommercialRevenueSummaryAsync_AggregatesBeyond100InvoicesAtSqlLayer()
    {
        await using var harness = new QuotaCounterTestHarness();
        var internalTenantId = Guid.NewGuid();
        var commercialTenantId = Guid.NewGuid();

        await using (var seedCtx = harness.CreateContext(Guid.Empty))
        {
            var baseMonth = new DateTime(
                DateTime.UtcNow.Year,
                DateTime.UtcNow.Month,
                1,
                12,
                0,
                0,
                DateTimeKind.Utc
            );
            // Seed 120 paid commercial invoices (previously truncated by GetPagedByTenantAsync page cap = 100!)
            for (var i = 0; i < 120; i++)
            {
                seedCtx.Invoices.Add(
                    new Invoice
                    {
                        Id = Guid.NewGuid(),
                        TenantId = commercialTenantId,
                        InvoiceNumber = $"INV-COMM-{i:D4}",
                        SequenceNumber = i + 1,
                        Status = InvoiceStatus.Paid,
                        Total = 10m,
                        PaidAt = baseMonth.AddMonths(-(i % 3)),
                    }
                );
            }

            // Internal tenant invoice must be excluded
            seedCtx.Invoices.Add(
                new Invoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = internalTenantId,
                    InvoiceNumber = "INV-INT-0001",
                    SequenceNumber = 999,
                    Status = InvoiceStatus.Paid,
                    Total = 9999m,
                    PaidAt = baseMonth,
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        var sqlCounter = new SqlCounter();
        var rlsElevation = Substitute.For<IRlsElevationScope>();
        rlsElevation.CurrentReason.Returns(RlsElevationReason.PlatformCrossTenant);

        await using var readCtx = harness.CreateContext(Guid.Empty, sqlCounter);
        var repo = new InvoiceRepository(readCtx, rlsElevation: rlsElevation);

        var trendStart = new DateTime(
            DateTime.UtcNow.Year,
            DateTime.UtcNow.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Utc
        ).AddMonths(-11);
        var summary = await repo.GetPaidCommercialRevenueSummaryAsync(
            [internalTenantId],
            trendStart,
            CancellationToken.None
        );

        summary.Should().NotBeNull();
        summary!.TotalRevenue.Should().Be(1200m);
        summary.MonthlyRevenueByYearMonth.Values.Sum().Should().Be(1200m);
        sqlCounter.Count.Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task GetBillingDashboard_UsesSqlInvoiceSummaryAndEditionGetAll_ZeroGetByIdEditionLoop()
    {
        var commEditionId = Guid.NewGuid();
        var intEditionId = Guid.NewGuid();

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.CountActiveAsync(null, Arg.Any<CancellationToken>()).Returns(10);
        subRepo.CountTrialingAsync(null, Arg.Any<CancellationToken>()).Returns(2);
        subRepo
            .CountCancelledSinceAsync(Arg.Any<DateTime>(), null, Arg.Any<CancellationToken>())
            .Returns(1);
        subRepo.ComputeMrrAsync(null, Arg.Any<CancellationToken>()).Returns(1500m);
        subRepo
            .GetMonthlyNewSubscriptionCountsAsync(12, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<(DateTime, int)>());
        subRepo
            .GetEditionBreakdownAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<(Guid EditionId, int Count, decimal Revenue)>
                {
                    (commEditionId, 8, 1200m),
                    (intEditionId, 2, 0m),
                }
            );

        var nowMonth = DateTime.UtcNow.ToString("yyyy-MM");
        var invoiceRepo = Substitute.For<IInvoiceRepository>();
        invoiceRepo
            .GetPaidCommercialRevenueSummaryAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PaidCommercialRevenueSummary(
                    1200m,
                    new Dictionary<string, decimal> { [nowMonth] = 1200m }
                )
            );

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<Edition>
                {
                    new()
                    {
                        Id = commEditionId,
                        Name = "sports-pro",
                        DisplayNameEn = "Sports Pro",
                        Scope = EditionScope.Commercial,
                    },
                    new()
                    {
                        Id = intEditionId,
                        Name = "scripe-internal",
                        DisplayNameEn = "Internal",
                        Scope = EditionScope.Internal,
                    },
                }
            );

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        var tenantInfo = Substitute.For<ITenantInfoResolver>();
        tenantInfo
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        var perm = Substitute.For<IPermissionChecker>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsSuperUser.Returns(true);
        currentUser.IsSystemProtectedUser.Returns(true);
        currentUser.TenantId.Returns((Guid?)null);

        var handler = new GetBillingDashboardQueryHandler(
            subRepo,
            invoiceRepo,
            editionRepo,
            enc,
            tenantInfo,
            perm,
            currentUser
        );

        var result = await handler.Handle(
            new GetBillingDashboardQuery("USD"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalRevenue.Should().Be(1200m);
        result.Value.EditionBreakdown.Should().ContainSingle(e => e.EditionName == "Sports Pro");

        await invoiceRepo
            .Received(1)
            .GetPaidCommercialRevenueSummaryAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await invoiceRepo
            .DidNotReceive()
            .GetPagedByTenantAsync(
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await editionRepo.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
        await editionRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CustomerAccountSubscriptionRepository_CountActiveByPlanIdsAsync_BatchesAndChunksOver500PlansForOracle()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var planIds = Enumerable.Range(0, 550).Select(_ => Guid.NewGuid()).ToList();

        await using (var seedCtx = harness.CreateContext(tenantId))
        {
            foreach (var planId in planIds)
            {
                seedCtx.TenantPlans.Add(
                    new TenantPlan
                    {
                        Id = planId,
                        TenantId = tenantId,
                        Name = $"Plan-{planId:N}",
                    }
                );
            }

            seedCtx.CustomerAccountSubscriptions.AddRange(
                new CustomerAccountSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantPlanId = planIds[0],
                    CustomerAccountId = Guid.NewGuid(),
                    Status = CustomerAccountSubscriptionStatus.Active,
                },
                new CustomerAccountSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantPlanId = planIds[0],
                    CustomerAccountId = Guid.NewGuid(),
                    Status = CustomerAccountSubscriptionStatus.Trial,
                },
                new CustomerAccountSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantPlanId = planIds[0],
                    CustomerAccountId = Guid.NewGuid(),
                    Status = CustomerAccountSubscriptionStatus.Cancelled,
                },
                new CustomerAccountSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantPlanId = planIds[549],
                    CustomerAccountId = Guid.NewGuid(),
                    Status = CustomerAccountSubscriptionStatus.Free,
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        var sqlCounter = new SqlCounter();
        await using var readCtx = harness.CreateContext(tenantId, sqlCounter);
        var repo = new CustomerAccountSubscriptionRepository(readCtx);

        var counts = await repo.CountActiveByPlanIdsAsync(planIds, CancellationToken.None);

        counts.Should().NotBeNull();
        counts![planIds[0]].Should().Be(2); // Active + Trial only (Cancelled excluded)
        counts[planIds[549]].Should().Be(1);
        sqlCounter.Count.Should().Be(2); // 550 IDs => 2 Oracle-safe 500-item SQL GROUP BY chunks

        // Verify GetTenantPlansQueryHandler uses batched CountActiveByPlanIdsAsync once
        var plansRepo = Substitute.For<ITenantPlanRepository>();
        plansRepo
            .GetPagedAsync(tenantId, 1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns(
                (
                    new List<TenantPlan>
                    {
                        new()
                        {
                            Id = planIds[0],
                            TenantId = tenantId,
                            Name = "Gold",
                        },
                        new()
                        {
                            Id = planIds[549],
                            TenantId = tenantId,
                            Name = "Silver",
                        },
                    },
                    2
                )
            );
        var subsMock = Substitute.For<ICustomerAccountSubscriptionRepository>();
        subsMock
            .CountActiveByPlanIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, int> { [planIds[0]] = 2, [planIds[549]] = 1 });

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant").Returns(tenantId);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        var plansHandler = new GetTenantPlansQueryHandler(
            plansRepo,
            subsMock,
            enc,
            Substitute.For<Core.Application.Localization.ILocalizer>()
        );
        var plansRes = await plansHandler.Handle(
            new GetTenantPlansQuery("enc-tenant", 1, 20),
            CancellationToken.None
        );

        plansRes.IsSuccess.Should().BeTrue();
        plansRes.Value.Items.Select(p => p.ActiveSubscriberCount).Should().Equal(2, 1);
        await subsMock
            .Received(1)
            .CountActiveByPlanIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await subsMock
            .DidNotReceive()
            .CountActiveByPlanAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
