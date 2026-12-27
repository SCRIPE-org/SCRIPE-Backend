using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Events;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class WebhookOrchestratorPaymentStateTests
{
    private readonly ISubscriptionRepository _subscriptions =
        Substitute.For<ISubscriptionRepository>();
    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly IPaymentTransactionRepository _transactions =
        Substitute.For<IPaymentTransactionRepository>();
    private readonly ICustomerAccountSubscriptionRepository _customerAccountSubscriptions =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
    private readonly ICommissionLedgerRepository _commissionLedger =
        Substitute.For<ICommissionLedgerRepository>();
    private readonly ITenantStripeAccountRepository _stripeAccounts =
        Substitute.For<ITenantStripeAccountRepository>();
    private readonly IConnectPlatformSettingsRepository _settings =
        Substitute.For<IConnectPlatformSettingsRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();

    [Fact]
    public async Task RecordTenantPaymentFailureAsync_KnownSubscription_AddsFailedAuditTransaction()
    {
        var subscriptionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _subscriptions
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscription { Id = subscriptionId, TenantId = tenantId });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var result = await CreateSut()
            .RecordTenantPaymentFailureAsync(
                subscriptionId.ToString(),
                PaymentGatewayType.Paymob,
                "paymob_txn_failed",
                125m,
                Currency.EGP,
                "declined\r\nunsafe detail",
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _transactions
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(transaction =>
                    transaction.TenantId == tenantId
                    && transaction.Gateway == PaymentGatewayType.Paymob
                    && transaction.GatewayTransactionId == "paymob_txn_failed"
                    && transaction.Amount == 125m
                    && transaction.Currency == Currency.EGP
                    && transaction.Status == TransactionStatus.Failed
                    && transaction.FailureReason == "declined  unsafe detail"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordTenantRecurringPaymentAsync_ExistingTransaction_SkipsDuplicate()
    {
        _transactions
            .GetByGatewayTransactionIdAsync("paymob_txn", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction { Id = Guid.NewGuid(), GatewayTransactionId = "paymob_txn" }
            );

        var result = await CreateSut()
            .RecordTenantRecurringPaymentAsync(
                "paymob_order",
                PaymentGatewayType.Paymob,
                "paymob_txn",
                500m,
                Currency.SAR,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _transactions
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordTenantRecurringPaymentAsync_UnknownSubscription_FailsWithoutWritingUnboundPayment()
    {
        _subscriptions
            .GetByGatewaySubscriptionIdAsync("missing-subscription", Arg.Any<CancellationToken>())
            .Returns((TenantSubscription?)null);

        var result = await CreateSut()
            .RecordTenantRecurringPaymentAsync(
                "missing-subscription",
                PaymentGatewayType.PayPal,
                "sale-1",
                125m,
                Currency.EUR,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.SubscriptionNotFound");
        await _transactions
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordTenantRefundAsync_OriginalPayment_UsesOriginalTenantAndCurrency()
    {
        var tenantId = Guid.NewGuid();
        _transactions
            .GetByGatewayTransactionIdAsync("paymob_txn_refund", Arg.Any<CancellationToken>())
            .Returns((PaymentTransaction?)null);
        _transactions
            .GetByGatewayTransactionIdAsync("paymob_txn", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = "paymob_txn",
                    Currency = Currency.EGP,
                    Amount = 750m,
                    Status = TransactionStatus.Succeeded,
                }
            );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var result = await CreateSut()
            .RecordTenantRefundAsync(
                "paymob_txn",
                750m,
                PaymentGatewayType.Paymob,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _transactions
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(transaction =>
                    transaction.TenantId == tenantId
                    && transaction.GatewayTransactionId == "paymob_txn_refund"
                    && transaction.Amount == -750m
                    && transaction.Currency == Currency.EGP
                    && transaction.Status == TransactionStatus.Refunded
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RecordTenantRefundAsync_UnknownOriginalPayment_FailsWithoutWritingUnboundRefund()
    {
        _transactions
            .GetByGatewayTransactionIdAsync("missing-sale", Arg.Any<CancellationToken>())
            .Returns((PaymentTransaction?)null);

        var result = await CreateSut()
            .RecordTenantRefundAsync(
                "missing-sale",
                "refund-1",
                125m,
                Currency.EUR,
                PaymentGatewayType.PayPal,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.OriginalTransactionNotFound");
        await _transactions
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordTenantRefundAsync_UsesRefundIdentityAndOriginalPaymentCurrency()
    {
        var tenantId = Guid.NewGuid();
        _transactions
            .GetByGatewayTransactionIdAsync("paypal-refund-1_refund", Arg.Any<CancellationToken>())
            .Returns((PaymentTransaction?)null);
        _transactions
            .GetByGatewayTransactionIdAsync("paypal-sale-1", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Gateway = PaymentGatewayType.PayPal,
                    GatewayTransactionId = "paypal-sale-1",
                    Currency = Currency.EUR,
                    Amount = 200m,
                    Status = TransactionStatus.Succeeded,
                }
            );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var result = await CreateSut()
            .RecordTenantRefundAsync(
                "paypal-sale-1",
                "paypal-refund-1",
                125m,
                Currency.EUR,
                PaymentGatewayType.PayPal,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _transactions
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(transaction =>
                    transaction.TenantId == tenantId
                    && transaction.GatewayTransactionId == "paypal-refund-1_refund"
                    && transaction.Amount == -125m
                    && transaction.Currency == Currency.EUR
                    && transaction.Status == TransactionStatus.Refunded
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RecordTenantRefundAsync_CurrencyMismatch_FailsWithoutWritingRefund()
    {
        var tenantId = Guid.NewGuid();
        _transactions
            .GetByGatewayTransactionIdAsync("paypal-refund-1_refund", Arg.Any<CancellationToken>())
            .Returns((PaymentTransaction?)null);
        _transactions
            .GetByGatewayTransactionIdAsync("paypal-sale-1", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Gateway = PaymentGatewayType.PayPal,
                    GatewayTransactionId = "paypal-sale-1",
                    Currency = Currency.USD,
                    Amount = 200m,
                    Status = TransactionStatus.Succeeded,
                }
            );

        var result = await CreateSut()
            .RecordTenantRefundAsync(
                "paypal-sale-1",
                "paypal-refund-1",
                125m,
                Currency.EUR,
                PaymentGatewayType.PayPal,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.RefundCurrencyMismatch");
        await _transactions
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordTenantRefundAsync_ExistingRefund_SkipsDuplicate()
    {
        _transactions
            .GetByGatewayTransactionIdAsync("paymob_txn_refund", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    GatewayTransactionId = "paymob_txn_refund",
                    Status = TransactionStatus.Refunded,
                }
            );

        var result = await CreateSut()
            .RecordTenantRefundAsync(
                "paymob_txn",
                750m,
                PaymentGatewayType.Paymob,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _transactions
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActivateTenantSubscriptionAsync_ExistingTransaction_SkipsDuplicateSideEffects()
    {
        _transactions
            .GetByGatewayTransactionIdAsync("paymob_txn", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    GatewayTransactionId = "paymob_txn",
                    Status = TransactionStatus.Succeeded,
                }
            );

        var result = await CreateSut()
            .ActivateTenantSubscriptionAsync(
                Guid.NewGuid(),
                PaymentGatewayType.Paymob,
                "card_token",
                "paymob_order",
                750m,
                Currency.EGP,
                "paymob_txn",
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _subscriptions
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _publisher
            .DidNotReceive()
            .Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>());
    }

    private WebhookOrchestrator CreateSut() =>
        new(
            _subscriptions,
            _invoices,
            _transactions,
            _customerAccountSubscriptions,
            _commissionLedger,
            _stripeAccounts,
            _settings,
            _unitOfWork,
            _featureCache,
            _publisher,
            Substitute.For<ILogger<WebhookOrchestrator>>()
        );
}
