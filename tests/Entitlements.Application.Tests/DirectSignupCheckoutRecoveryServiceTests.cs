using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Settings;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Constants;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Builders;

namespace Entitlements.Application.Tests;

public class DirectSignupCheckoutRecoveryServiceTests
{
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly IInvoiceRepository _invoiceRepo = Substitute.For<IInvoiceRepository>();
    private readonly IPaymentTransactionRepository _transactionRepo =
        Substitute.For<IPaymentTransactionRepository>();
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IEditionPriceRepository _editionPriceRepo =
        Substitute.For<IEditionPriceRepository>();
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo =
        Substitute.For<IPendingSignupSessionRepository>();
    private readonly ITenantProvisioner _tenantProvisioner = Substitute.For<ITenantProvisioner>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ILogger<DirectSignupCheckoutRecoveryService> _logger = Substitute.For<
        ILogger<DirectSignupCheckoutRecoveryService>
    >();

    [Fact]
    public async Task RecoverPaidSession_ValidReadBack_ProvisionsAndCompletesPendingSession()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        const string encryptedEditionId = "enc_edition";
        const string encryptedTenantId = "enc_tenant";
        const string encryptedSubscriptionId = "enc_subscription";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithId(subscriptionId)
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();

        _enc.TryDecrypt(encryptedEditionId).Returns(editionId);
        _enc.TryDecrypt(encryptedTenantId).Returns(tenantId);
        _enc.TryDecrypt(encryptedSubscriptionId).Returns(subscriptionId);
        _editionPriceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 49.99m,
                }
            );
        _tenantProvisioner
            .ProvisionAsync(
                Arg.Any<string>(),
                $"signup-{pendingSessionId:N}",
                "buyer@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Any<string?>(),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            )
            .Returns(
                new TenantProvisionResult(
                    encryptedTenantId,
                    "enc_admin",
                    "admin",
                    "buyer@example.com",
                    "https://setup",
                    encryptedSubscriptionId
                )
            );
        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                CreatePaidGatewaySession(pendingSessionId, encryptedEditionId),
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        pendingSession.Status.Should().Be("Completed");
        pendingSession.TenantId.Should().Be(encryptedTenantId);
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.GatewaySubscriptionId.Should().Be("sub_direct");
        await _transactionRepo
            .Received(1)
            .GetByGatewayTransactionIdAsync(
                "stripe:payment_intent:pi_direct",
                Arg.Any<CancellationToken>()
            );
        await _transactionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(t =>
                    t.GatewayTransactionId == "stripe:payment_intent:pi_direct"
                ),
                Arg.Any<CancellationToken>()
            );
        _featureCache.Received(1).InvalidateTenant(tenantId);
    }

    [Fact]
    public async Task RecoverPaidSession_WebhookAlreadyCreatedTransaction_DoesNotCreateDuplicateTransaction()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        const string encryptedEditionId = "enc_edition";
        const string encryptedTenantId = "enc_tenant";
        const string encryptedSubscriptionId = "enc_subscription";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithId(subscriptionId)
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();

        _enc.TryDecrypt(encryptedEditionId).Returns(editionId);
        _enc.TryDecrypt(encryptedTenantId).Returns(tenantId);
        _enc.TryDecrypt(encryptedSubscriptionId).Returns(subscriptionId);
        _editionPriceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 49.99m,
                }
            );
        _tenantProvisioner
            .ProvisionAsync(
                Arg.Any<string>(),
                $"signup-{pendingSessionId:N}",
                "buyer@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Any<string?>(),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            )
            .Returns(
                new TenantProvisionResult(
                    encryptedTenantId,
                    "enc_admin",
                    "admin",
                    "buyer@example.com",
                    "https://setup",
                    encryptedSubscriptionId
                )
            );
        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);
        _transactionRepo
            .GetByGatewayTransactionIdAsync(
                "stripe:payment_intent:pi_direct",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Gateway = PaymentGatewayType.Stripe,
                    GatewayTransactionId = "stripe:payment_intent:pi_direct",
                    Status = TransactionStatus.Succeeded,
                }
            );

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                CreatePaidGatewaySession(pendingSessionId, encryptedEditionId),
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        pendingSession.Status.Should().Be("Completed");
        await _transactionRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecoverPaidSession_MissingDirectFlowMarker_FailsClosed()
    {
        var pendingSessionId = Guid.NewGuid();
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = "enc_edition",
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        var gatewaySession = CreatePaidGatewaySession(pendingSessionId, "enc_edition");
        gatewaySession.Metadata.Remove("scr_checkout_flow");

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                gatewaySession,
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        pendingSession.Status.Should().Be("Failed");
        await _tenantProvisioner
            .DidNotReceive()
            .ProvisionAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<decimal?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>()
            );
    }

    [Fact]
    public async Task RecoverPaidSession_GatewayCurrencyMismatch_FailsClosed()
    {
        var pendingSessionId = Guid.NewGuid();
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = "enc_edition",
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        var gatewaySession = CreatePaidGatewaySession(pendingSessionId, "enc_edition") with
        {
            Currency = "eur",
        };

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                gatewaySession,
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        pendingSession.Status.Should().Be("Failed");
        pendingSession.Notes.Should().Contain("gateway currency");
        await _tenantProvisioner
            .DidNotReceive()
            .ProvisionAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<decimal?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>()
            );
    }

    [Fact]
    public async Task RecoverPaidSession_ProvisioningThrows_MarksRecoveryPending()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        const string encryptedEditionId = "enc_edition";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        _enc.TryDecrypt(encryptedEditionId).Returns(editionId);
        _editionPriceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 49.99m,
                }
            );
        _tenantProvisioner
            .ProvisionAsync(
                Arg.Any<string>(),
                $"signup-{pendingSessionId:N}",
                "buyer@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Any<string?>(),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            )
            .Returns<Task<TenantProvisionResult>>(_ =>
                throw new TimeoutException("gateway timeout")
            );

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                CreatePaidGatewaySession(pendingSessionId, encryptedEditionId),
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Billing.DirectCheckoutRecoveryPending");
        pendingSession.Status.Should().Be("RecoveryPending");
        pendingSession.Notes.Should().Contain("Tenant provisioning failed");
    }

    [Fact]
    public async Task RecoverPaidSession_TenantCreatedWithoutSubscription_MarksRecoveryPending()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        const string encryptedEditionId = "enc_edition";
        const string encryptedTenantId = "enc_tenant";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        _enc.TryDecrypt(encryptedEditionId).Returns(editionId);
        _enc.TryDecrypt(encryptedTenantId).Returns(tenantId);
        _editionPriceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 49.99m,
                }
            );
        _tenantProvisioner
            .ProvisionAsync(
                Arg.Any<string>(),
                $"signup-{pendingSessionId:N}",
                "buyer@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Any<string?>(),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            )
            .Returns(
                new TenantProvisionResult(
                    encryptedTenantId,
                    string.Empty,
                    $"signup-{pendingSessionId:N}_admin",
                    "buyer@example.com",
                    string.Empty,
                    SubscriptionId: null,
                    EditionAssignmentError: "Tenant created; subscription assignment unavailable."
                )
            );

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                CreatePaidGatewaySession(pendingSessionId, encryptedEditionId),
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Billing.DirectCheckoutRecoveryPending");
        pendingSession.Status.Should().Be("RecoveryPending");
        pendingSession.TenantId.Should().Be(encryptedTenantId);
    }

    [Fact]
    public async Task RecoverPaidSession_GatewayIdentityMismatch_FailsClosed()
    {
        var pendingSessionId = Guid.NewGuid();
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_direct",
            PaymentGateway = PaymentGatewayType.Paymob.ToString(),
            EditionId = "enc_edition",
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };
        var gatewaySession = CreatePaidGatewaySession(pendingSessionId, "enc_edition");
        gatewaySession.Metadata["payment_gateway"] = PaymentGatewayType.Stripe.ToString();

        var result = await CreateSut()
            .RecoverPaidSessionAsync(
                pendingSession,
                gatewaySession,
                retryProcessingWithoutTenant: false,
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Billing.DirectCheckoutRecoveryFailed");
        pendingSession.Status.Should().Be("Failed");
        pendingSession.Notes.Should().Contain("gateway did not match");
        await _tenantProvisioner
            .DidNotReceive()
            .ProvisionAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<decimal?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>()
            );
    }

    private DirectSignupCheckoutRecoveryService CreateSut() =>
        new(
            _subscriptionRepo,
            _invoiceRepo,
            _transactionRepo,
            _editionRepo,
            _editionPriceRepo,
            _pendingSignupSessionRepo,
            _tenantProvisioner,
            _unitOfWork,
            _publisher,
            _featureCache,
            _enc,
            Options.Create(new BrandingSettings { MetricsPrefix = "scr" }),
            _logger
        );

    private static GatewayCheckoutSessionInfo CreatePaidGatewaySession(
        Guid pendingSessionId,
        string encryptedEditionId
    ) =>
        new()
        {
            SessionId = "cs_direct",
            Status = "complete",
            PaymentStatus = "paid",
            Mode = "subscription",
            Currency = "usd",
            AmountTotal = 49.99m,
            GatewayCustomerId = "cus_direct",
            GatewaySubscriptionId = "sub_direct",
            GatewayPaymentIntentId = "pi_direct",
            Metadata = new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
            },
        };
}
