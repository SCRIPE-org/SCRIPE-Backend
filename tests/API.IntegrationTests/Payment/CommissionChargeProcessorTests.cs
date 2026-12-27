using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace API.IntegrationTests.Payment;

/// <summary>Verifies commission charging durability across ambiguous and retry outcomes.</summary>
[Collection("DatabaseCollection")]
public sealed class CommissionChargeProcessorTests : BaseIntegrationTest
{
    public CommissionChargeProcessorTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task PaymobUnknown_ReconcilesSameAttemptWithoutSecondCharge()
    {
        var fixture = await CommissionFixture.CreateAsync(
            PaymobChargeOutcome.Unknown,
            Factory.ConnectionString
        );

        var first = await fixture.ProcessAsync();
        first.Status.Should().Be(CommissionChargeProcessingStatus.AwaitingReconciliation);

        fixture.Paymob.ReconciliationState = PaymobOrderState.Succeeded;
        var second = await fixture.ProcessAsync();
        var third = await fixture.ProcessAsync();

        second.Status.Should().Be(CommissionChargeProcessingStatus.Paid);
        second.StateChanged.Should().BeTrue();
        third.Status.Should().Be(CommissionChargeProcessingStatus.Paid);
        third.StateChanged.Should().BeFalse();
        fixture.Paymob.ChargeCalls.Should().Be(1);
        fixture.Paymob.ReadBackCalls.Should().Be(1);
        fixture.Paymob.Amounts.Should().ContainSingle().Which.Should().Be(10_555);

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        (await db.CommissionChargeAttempts.IgnoreQueryFilters().CountAsync()).Should().Be(1);
        (await db.CommissionInvoices.IgnoreQueryFilters().SingleAsync())
            .Status.Should()
            .Be(CommissionInvoiceStatus.Paid);
        (await db.CommissionLedgerEntries.IgnoreQueryFilters().SingleAsync())
            .Status.Should()
            .Be(CommissionLedgerStatus.Paid);
    }

    [Fact]
    public async Task ConfirmedDecline_UsesBackoffThenCreatesNextSequence()
    {
        var fixture = await CommissionFixture.CreateAsync(
            PaymobChargeOutcome.Declined,
            Factory.ConnectionString
        );

        var first = await fixture.ProcessAsync();
        var premature = await fixture.ProcessAsync();
        fixture.Clock.Advance(TimeSpan.FromDays(1).Add(TimeSpan.FromMinutes(1)));
        var retry = await fixture.ProcessAsync();

        first.Status.Should().Be(CommissionChargeProcessingStatus.Declined);
        premature.Status.Should().Be(CommissionChargeProcessingStatus.Skipped);
        retry.Status.Should().Be(CommissionChargeProcessingStatus.Declined);
        fixture.Paymob.ChargeCalls.Should().Be(2);

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var attempts = await db
            .CommissionChargeAttempts.IgnoreQueryFilters()
            .OrderBy(attempt => attempt.Sequence)
            .ToListAsync();
        attempts.Select(attempt => attempt.Sequence).Should().Equal(1, 2);
        attempts
            .Should()
            .OnlyContain(attempt => attempt.Status == CommissionChargeAttemptStatus.Declined);
    }

    [Fact]
    public async Task GatewayChangesDuringUnknownOutcome_DoesNotChargeAnotherProvider()
    {
        var fixture = await CommissionFixture.CreateAsync(
            PaymobChargeOutcome.Unknown,
            Factory.ConnectionString
        );
        await fixture.ProcessAsync();

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var subscription = await db.TenantSubscriptions.IgnoreQueryFilters().SingleAsync();
            subscription.PaymentGateway = PaymentGatewayType.Stripe;
            subscription.GatewayCustomerId = "stripe-customer";
            await db.SaveChangesAsync();
        }

        var result = await fixture.ProcessAsync();

        result.Status.Should().Be(CommissionChargeProcessingStatus.AwaitingReconciliation);
        result.Reason.Should().Contain("gateway changed");
        fixture.Paymob.ChargeCalls.Should().Be(1);
        fixture.Paymob.ReadBackCalls.Should().Be(0);
    }

    private sealed class CommissionFixture
    {
        private CommissionFixture(
            ServiceProvider services,
            FakePaymobClient paymob,
            MutableClock clock,
            Guid invoiceId
        )
        {
            Services = services;
            Paymob = paymob;
            Clock = clock;
            InvoiceId = invoiceId;
        }

        public ServiceProvider Services { get; }
        public FakePaymobClient Paymob { get; }
        public MutableClock Clock { get; }
        public Guid InvoiceId { get; }

        public async Task<CommissionChargeProcessingResult> ProcessAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            return await scope
                .ServiceProvider.GetRequiredService<ICommissionChargeProcessor>()
                .ProcessAsync(InvoiceId);
        }

        public static async Task<CommissionFixture> CreateAsync(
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
            services.AddScoped<ICommissionInvoiceRepository, CommissionInvoiceRepository>();
            services.AddScoped<
                ICommissionChargeAttemptRepository,
                CommissionChargeAttemptRepository
            >();
            services.AddScoped<ICommissionLedgerRepository, CommissionLedgerRepository>();
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();
            services.AddScoped<ICommissionChargeGateway, PaymobCommissionChargeGateway>();
            services.AddScoped<ICommissionChargeProcessor, CommissionChargeProcessor>();

            var clock = new MutableClock(new DateTime(2026, 6, 20, 12, 0, 0, DateTimeKind.Utc));
            var paymob = new FakePaymobClient(outcome);
            services.AddSingleton<IDateTimeProvider>(clock);
            services.AddSingleton<IPaymobRecurringChargeClient>(paymob);
            var provider = services.BuildServiceProvider(validateScopes: true);

            var tenantId = Guid.NewGuid();
            var invoiceId = Guid.NewGuid();
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var edition = new Edition
            {
                Id = Guid.NewGuid(),
                Name = "commission-test",
                GracePeriodDays = 7,
                CreatedAt = clock.UtcNow,
            };
            db.Editions.Add(edition);
            db.TenantSubscriptions.Add(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EditionId = edition.Id,
                    Edition = edition,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = clock.UtcNow.AddMonths(-1),
                    EndDate = clock.UtcNow.AddMonths(1),
                    Currency = Currency.KWD,
                    PaymentGateway = PaymentGatewayType.Paymob,
                    GatewayCustomerId = "paymob-card-token",
                    CreatedAt = clock.UtcNow,
                }
            );
            db.CommissionInvoices.Add(
                new CommissionInvoice
                {
                    Id = invoiceId,
                    TenantId = tenantId,
                    InvoiceNumber = "CINV-2026-00001",
                    SequenceNumber = 1,
                    PeriodStart = clock.UtcNow.AddMonths(-1),
                    PeriodEnd = clock.UtcNow,
                    TotalCommission = 10.555m,
                    Currency = Currency.KWD,
                    Status = CommissionInvoiceStatus.Pending,
                    DueDate = clock.UtcNow.AddDays(7),
                    ChargeGateway = PaymentGatewayType.Paymob,
                    CreatedAt = clock.UtcNow,
                }
            );
            db.CommissionLedgerEntries.Add(
                new CommissionLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CustomerAccountSubscriptionId = Guid.NewGuid(),
                    CommissionInvoiceId = invoiceId,
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = "user-payment-1",
                    GrossAmount = 105.55m,
                    CommissionRate = 0.10m,
                    CommissionAmount = 10.555m,
                    Currency = Currency.KWD,
                    Status = CommissionLedgerStatus.Invoiced,
                    CreatedAt = clock.UtcNow,
                }
            );
            await db.SaveChangesAsync();
            return new CommissionFixture(provider, paymob, clock, invoiceId);
        }
    }

    private sealed class MutableClock(DateTime utcNow) : IDateTimeProvider
    {
        public DateTime UtcNow { get; private set; } = utcNow;
        public DateTime Now => UtcNow.ToLocalTime();

        public void Advance(TimeSpan duration) => UtcNow = UtcNow.Add(duration);
    }

    private sealed class FakePaymobClient(PaymobChargeOutcome chargeOutcome)
        : IPaymobRecurringChargeClient
    {
        public int ChargeCalls { get; private set; }
        public int ReadBackCalls { get; private set; }
        public List<long> Amounts { get; } = [];
        public PaymobOrderState ReconciliationState { get; set; } = PaymobOrderState.Pending;

        public Task<long> CreateOrderAsync(
            long amountInSmallestUnit,
            string currency,
            string merchantOrderId,
            CancellationToken cancellationToken = default
        )
        {
            Amounts.Add(amountInSmallestUnit);
            merchantOrderId.Should().StartWith("scripe-commission-");
            return Task.FromResult(987654L + Amounts.Count);
        }

        public Task<string> CreatePaymentKeyAsync(
            long orderId,
            long amountInSmallestUnit,
            string currency,
            CancellationToken cancellationToken = default
        ) => Task.FromResult("paymob-payment-key");

        public Task<PaymobChargeResult> ChargeTokenAsync(
            string cardToken,
            string paymentToken,
            CancellationToken cancellationToken = default
        )
        {
            ChargeCalls++;
            return Task.FromResult(
                chargeOutcome == PaymobChargeOutcome.Declined
                    ? new PaymobChargeResult(
                        chargeOutcome,
                        $"declined-{ChargeCalls}",
                        "card_declined"
                    )
                    : new PaymobChargeResult(chargeOutcome, null, "response unavailable")
            );
        }

        public Task<PaymobOrderStatus> GetOrderStatusAsync(
            long orderId,
            long expectedAmountInSmallestUnit,
            string expectedCurrency,
            CancellationToken cancellationToken = default
        )
        {
            ReadBackCalls++;
            return Task.FromResult(
                ReconciliationState == PaymobOrderState.Succeeded
                    ? new PaymobOrderStatus(ReconciliationState, "paymob-paid-1", null)
                    : new PaymobOrderStatus(ReconciliationState, null, null)
            );
        }
    }
}
