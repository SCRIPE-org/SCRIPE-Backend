using AstraFlow.Assertions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace API.IntegrationTests.Payment;

/// <summary>Verifies recurring Paymob renewal durability and no-blind-retry behavior.</summary>
[Collection("DatabaseCollection")]
public sealed class PaymobRecurringBillingJobTests : BaseIntegrationTest
{
    public PaymobRecurringBillingJobTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task ExecuteAsync_SuccessfulCharge_ExtendsSubscriptionExactlyOnce()
    {
        var fixture = await RecurringFixture.CreateAsync(
            PaymobChargeOutcome.Succeeded,
            Factory.ConnectionString
        );

        await fixture.Job.ExecuteAsync();
        await fixture.Job.ExecuteAsync();

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var subscription = await db
            .TenantSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync();
        var attempt = await db
            .RecurringBillingAttempts.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync();

        subscription.EndDate.Should().Be(fixture.InitialPeriodEnd.AddMonths(1));
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        attempt.Status.Should().Be(RecurringBillingAttemptStatus.Succeeded);
        attempt.AttemptCount.Should().Be(1);
        (await db.PaymentTransactions.IgnoreQueryFilters().CountAsync()).Should().Be(1);
        fixture.Charger.ChargeCalls.Should().Be(1);
        fixture
            .Charger.MerchantOrderIds.Should()
            .ContainSingle()
            .Which.Should()
            .StartWith("scripe-recurring-");
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCharge_ReconcilesPaidOrderWithoutSecondCharge()
    {
        var fixture = await RecurringFixture.CreateAsync(
            PaymobChargeOutcome.Unknown,
            Factory.ConnectionString
        );

        await fixture.Job.ExecuteAsync();

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var attempt = await db.RecurringBillingAttempts.IgnoreQueryFilters().SingleAsync();
            attempt.Status.Should().Be(RecurringBillingAttemptStatus.RequiresReview);
            attempt.ChargeStartedAt = DateTime.UtcNow.AddMinutes(-10);
            await db.SaveChangesAsync();
        }

        fixture.Charger.ReconciliationState = PaymobOrderState.Succeeded;
        await fixture.Job.ExecuteAsync();

        await using var verifyScope = fixture.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var subscription = await verifyDb
            .TenantSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync();
        var completedAttempt = await verifyDb
            .RecurringBillingAttempts.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync();

        completedAttempt.Status.Should().Be(RecurringBillingAttemptStatus.Succeeded);
        subscription.EndDate.Should().Be(fixture.InitialPeriodEnd.AddMonths(1));
        (await verifyDb.PaymentTransactions.IgnoreQueryFilters().CountAsync()).Should().Be(1);
        fixture.Charger.ChargeCalls.Should().Be(1, "an uncertain charge must only be reconciled");
        fixture.Charger.ReadBackCalls.Should().BeGreaterThan(0);
    }

    private sealed class RecurringFixture
    {
        private RecurringFixture(
            ServiceProvider services,
            FakeRecurringChargeClient charger,
            DateTime initialPeriodEnd
        )
        {
            Services = services;
            Charger = charger;
            InitialPeriodEnd = initialPeriodEnd;
            Job = new PaymobRecurringBillingJob(
                services,
                services.GetRequiredService<ILogger<PaymobRecurringBillingJob>>()
            );
        }

        public ServiceProvider Services { get; }
        public FakeRecurringChargeClient Charger { get; }
        public DateTime InitialPeriodEnd { get; }
        public PaymobRecurringBillingJob Job { get; }

        public static async Task<RecurringFixture> CreateAsync(
            PaymobChargeOutcome outcome,
            string connectionString
        )
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(
                new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString }
            );
            services.AddDbContext<PostgreSqlEntitlementsDbContext>(options =>
                options.UseNpgsql(connectionString)
            );
            services.AddScoped<EntitlementsDbContext>(provider =>
                provider.GetRequiredService<PostgreSqlEntitlementsDbContext>()
            );
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<
                IRecurringBillingAttemptRepository,
                RecurringBillingAttemptRepository
            >();
            services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
            services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();

            var charger = new FakeRecurringChargeClient(outcome);
            services.AddSingleton<IPaymobRecurringChargeClient>(charger);
            var provider = services.BuildServiceProvider(validateScopes: true);
            var periodEnd = DateTime.UtcNow.AddMinutes(-1);

            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var edition = new Edition
            {
                Id = Guid.NewGuid(),
                Name = "paymob-test",
                GracePeriodDays = 7,
                CreatedAt = DateTime.UtcNow,
            };
            db.Editions.Add(edition);
            db.TenantSubscriptions.Add(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = Guid.NewGuid(),
                    EditionId = edition.Id,
                    Edition = edition,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = periodEnd.AddMonths(-1),
                    EndDate = periodEnd,
                    TotalAmount = 10.555m,
                    Currency = Currency.KWD,
                    PaymentGateway = PaymentGatewayType.Paymob,
                    GatewayCustomerId = "saved-card-token",
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync();

            var due = await new SubscriptionRepository(db).GetPaymobSubscriptionsDueForRenewalAsync(
                DateTime.UtcNow.AddHours(24)
            );
            due.Should()
                .ContainSingle("the recurring job fixture must represent a due subscription");

            return new RecurringFixture(provider, charger, periodEnd);
        }
    }

    private sealed class FakeRecurringChargeClient(PaymobChargeOutcome chargeOutcome)
        : IPaymobRecurringChargeClient
    {
        public int ChargeCalls { get; private set; }
        public int ReadBackCalls { get; private set; }
        public List<string> MerchantOrderIds { get; } = [];
        public PaymobOrderState ReconciliationState { get; set; } = PaymobOrderState.Pending;

        public Task<long> CreateOrderAsync(
            long amountInSmallestUnit,
            string currency,
            string merchantOrderId,
            CancellationToken ct = default
        )
        {
            amountInSmallestUnit.Should().Be(10_555);
            currency.Should().Be("KWD");
            MerchantOrderIds.Add(merchantOrderId);
            return Task.FromResult(987654L);
        }

        public Task<string> CreatePaymentKeyAsync(
            long orderId,
            long amountInSmallestUnit,
            string currency,
            CancellationToken ct = default
        ) => Task.FromResult("payment-token");

        public Task<PaymobChargeResult> ChargeTokenAsync(
            string cardToken,
            string paymentToken,
            CancellationToken ct = default
        )
        {
            ChargeCalls++;
            return Task.FromResult(
                chargeOutcome == PaymobChargeOutcome.Succeeded
                    ? new PaymobChargeResult(chargeOutcome, "tx-123", null)
                    : new PaymobChargeResult(chargeOutcome, null, "Gateway response unavailable.")
            );
        }

        public Task<PaymobOrderStatus> GetOrderStatusAsync(
            long orderId,
            long expectedAmountInSmallestUnit,
            string expectedCurrency,
            CancellationToken ct = default
        )
        {
            ReadBackCalls++;
            return Task.FromResult(
                ReconciliationState == PaymobOrderState.Succeeded
                    ? new PaymobOrderStatus(ReconciliationState, "tx-123", null)
                    : new PaymobOrderStatus(ReconciliationState, null, null)
            );
        }
    }
}
