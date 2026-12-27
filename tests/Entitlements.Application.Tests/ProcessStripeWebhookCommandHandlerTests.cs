using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;
using Entitlements.Application.Constants;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Builders;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for ProcessStripeWebhookCommandHandler - the single most critical handler
/// in the billing engine. Covers all 7 event types + edge cases.
/// </summary>
public class ProcessStripeWebhookCommandHandlerTests
{
    // -- Mocks --
    private readonly IPaymentGateway _paymentGateway = Substitute.For<IPaymentGateway>();
    private readonly IPaymentGatewayResolver _paymentGatewayResolver =
        Substitute.For<IPaymentGatewayResolver>();
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly IInvoiceRepository _invoiceRepo = Substitute.For<IInvoiceRepository>();
    private readonly IPaymentTransactionRepository _transactionRepo =
        Substitute.For<IPaymentTransactionRepository>();
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IEditionPriceRepository _editionPriceRepo =
        Substitute.For<IEditionPriceRepository>();
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo =
        Substitute.For<IPendingSignupSessionRepository>();
    private readonly IStripeEventLogRepository _stripeEventLogRepo =
        Substitute.For<IStripeEventLogRepository>();
    private readonly ITenantProvisioner _tenantProvisioner = Substitute.For<ITenantProvisioner>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantUserEmailResolver _contactResolver =
        Substitute.For<ITenantUserEmailResolver>();
    private readonly ITenantInfoResolver _tenantInfoResolver =
        Substitute.For<ITenantInfoResolver>();
    private readonly ITenantUrlResolver _urlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly IDunningNotificationRepository _dunningRepo =
        Substitute.For<IDunningNotificationRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger = Substitute.For<
        ILogger<ProcessStripeWebhookCommandHandler>
    >();

    private readonly ProcessStripeWebhookCommandHandler _sut;

    private const string ValidPayload = "{}";
    private const string ValidSignature = "t=123,v1=abc";

    public ProcessStripeWebhookCommandHandlerTests()
    {
        var brandingOptions = Options.Create(new BrandingSettings { MetricsPrefix = "scr" });
        _invoiceRepo.GetNextSequenceNumberAsync(Arg.Any<CancellationToken>()).Returns(1);
        _paymentGatewayResolver.Resolve(PaymentGatewayType.Stripe).Returns(_paymentGateway);

        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);

        var processor = new StripeWebhookEventProcessor(
            _stripeEventLogRepo,
            _unitOfWork,
            _mediator,
            Substitute.For<ILogger<StripeWebhookEventProcessor>>()
        );

        _sut = new ProcessStripeWebhookCommandHandler(
            _paymentGatewayResolver,
            _stripeEventLogRepo,
            _unitOfWork,
            processor,
            _logger
        );

        var helper = new StripeWebhookHelper(
            _subscriptionRepo,
            _invoiceRepo,
            _transactionRepo,
            _editionRepo,
            _editionPriceRepo,
            _pendingSignupSessionRepo,
            _unitOfWork,
            _publisher,
            _featureCache,
            _emailSender,
            _contactResolver,
            _tenantInfoResolver,
            _urlResolver,
            _dunningRepo,
            brandingOptions,
            Substitute.For<ILogger<StripeWebhookHelper>>()
        );

        var checkoutHandler = new ProcessStripeCheckoutCompletedCommandHandler(
            _paymentGatewayResolver,
            _subscriptionRepo,
            _invoiceRepo,
            _transactionRepo,
            _editionRepo,
            _editionPriceRepo,
            _pendingSignupSessionRepo,
            helper,
            _tenantProvisioner,
            _unitOfWork,
            _publisher,
            _featureCache,
            _enc,
            brandingOptions,
            Substitute.For<ILogger<ProcessStripeCheckoutCompletedCommandHandler>>()
        );

        var asyncPaymentFailedHandler = new ProcessCheckoutAsyncPaymentFailedCommandHandler(
            _pendingSignupSessionRepo,
            _unitOfWork,
            helper,
            Substitute.For<ILogger<ProcessCheckoutAsyncPaymentFailedCommandHandler>>()
        );

        var checkoutExpiredHandler = new ProcessCheckoutExpiredCommandHandler(
            _subscriptionRepo,
            _pendingSignupSessionRepo,
            _unitOfWork,
            _publisher,
            helper,
            Substitute.For<ILogger<ProcessCheckoutExpiredCommandHandler>>()
        );

        var invoicePaidHandler = new ProcessInvoicePaidCommandHandler(
            _subscriptionRepo,
            _invoiceRepo,
            helper,
            _unitOfWork,
            _publisher,
            _featureCache,
            Substitute.For<ILogger<ProcessInvoicePaidCommandHandler>>()
        );

        var paymentFailedHandler = new ProcessPaymentFailedCommandHandler(
            _subscriptionRepo,
            _invoiceRepo,
            helper,
            _editionRepo,
            _unitOfWork,
            _featureCache,
            Substitute.For<ILogger<ProcessPaymentFailedCommandHandler>>()
        );

        var subscriptionDeletedHandler = new ProcessSubscriptionDeletedCommandHandler(
            _subscriptionRepo,
            _unitOfWork,
            helper,
            _featureCache,
            Substitute.For<ILogger<ProcessSubscriptionDeletedCommandHandler>>()
        );

        var subscriptionUpdatedHandler = new ProcessSubscriptionUpdatedCommandHandler(
            _subscriptionRepo,
            _transactionRepo,
            helper,
            _unitOfWork,
            _featureCache,
            Substitute.For<ILogger<ProcessSubscriptionUpdatedCommandHandler>>()
        );

        var trialWillEndHandler = new ProcessTrialWillEndCommandHandler(
            _subscriptionRepo,
            _dunningRepo,
            _tenantInfoResolver,
            _contactResolver,
            _urlResolver,
            _emailSender,
            _unitOfWork,
            Substitute.For<ILogger<ProcessTrialWillEndCommandHandler>>()
        );

        var chargeRefundedHandler = new ProcessChargeRefundedCommandHandler(
            _subscriptionRepo,
            _transactionRepo,
            _unitOfWork,
            Substitute.For<ILogger<ProcessChargeRefundedCommandHandler>>()
        );

        var paymentIntentSucceededHandler = new ProcessPaymentIntentSucceededCommandHandler(
            _transactionRepo,
            _userSubRepo,
            _unitOfWork,
            _publisher,
            _enc,
            Substitute.For<ILogger<ProcessPaymentIntentSucceededCommandHandler>>()
        );

        _mediator
            .Send(Arg.Any<ProcessStripeCheckoutCompletedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await checkoutHandler.Handle(
                    x.Arg<ProcessStripeCheckoutCompletedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessCheckoutAsyncPaymentFailedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await asyncPaymentFailedHandler.Handle(
                    x.Arg<ProcessCheckoutAsyncPaymentFailedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessCheckoutExpiredCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await checkoutExpiredHandler.Handle(
                    x.Arg<ProcessCheckoutExpiredCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessInvoicePaidCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await invoicePaidHandler.Handle(
                    x.Arg<ProcessInvoicePaidCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessPaymentFailedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await paymentFailedHandler.Handle(
                    x.Arg<ProcessPaymentFailedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessSubscriptionDeletedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await subscriptionDeletedHandler.Handle(
                    x.Arg<ProcessSubscriptionDeletedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessSubscriptionUpdatedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await subscriptionUpdatedHandler.Handle(
                    x.Arg<ProcessSubscriptionUpdatedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessTrialWillEndCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await trialWillEndHandler.Handle(
                    x.Arg<ProcessTrialWillEndCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessChargeRefundedCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await chargeRefundedHandler.Handle(
                    x.Arg<ProcessChargeRefundedCommand>(),
                    x.Arg<CancellationToken>()
                )
            );

        _mediator
            .Send(Arg.Any<ProcessPaymentIntentSucceededCommand>(), Arg.Any<CancellationToken>())
            .Returns(async x =>
                await paymentIntentSucceededHandler.Handle(
                    x.Arg<ProcessPaymentIntentSucceededCommand>(),
                    x.Arg<CancellationToken>()
                )
            );
    }

    [Fact]
    public async Task Handle_InvalidSignature_ReturnsFailure()
    {
        // Arrange
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.InvalidSignature");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------
    //  2. checkout.session.completed
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_CheckoutCompleted_ActivatesSubscription()
    {
        // Arrange
        var subscription = new SubscriptionBuilder().PendingPayment().WithAmount(49.99m).Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_subscription_id"] = subscription.Id.ToString(),
                ["stripe_customer_id"] = "cus_test",
                ["stripe_subscription_id"] = "sub_test",
                ["stripe_session_mode"] = "payment",
            }
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.IsActive.Should().BeTrue();
        subscription.GatewayCustomerId.Should().Be("cus_test");
        subscription.GatewaySubscriptionId.Should().Be("sub_test");
        await _invoiceRepo.Received(1).AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_ExistingTransaction_ReplaysCompletionEvents()
    {
        // Arrange - transaction already exists, but prior publish may have failed after commit.
        var subscription = new SubscriptionBuilder().Active().Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_subscription_id"] = subscription.Id.ToString(),
                ["stripe_checkout_session_id"] = "cs_retry",
                ["stripe_subscription_id"] = "sub_retry",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _transactionRepo
            .GetByGatewayTransactionIdAsync(
                "stripe:checkout_session:cs_retry",
                Arg.Any<CancellationToken>()
            )
            .Returns(new PaymentTransaction { Id = Guid.NewGuid() });
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
        await _publisher
            .Received()
            .Publish(
                Arg.Any<DomainEventNotification<SubscriptionChangedEvent>>(),
                Arg.Any<CancellationToken>()
            );
        await _publisher
            .Received()
            .Publish(Arg.Any<SignupCheckoutCompletedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutAsyncSucceeded_SameCheckoutSession_DoesNotDuplicateTransaction()
    {
        // Arrange - different Stripe event, same Checkout Session/payment already recorded.
        var subscription = new SubscriptionBuilder().Active().Build();
        var verification = CreateVerification(
            "checkout.session.async_payment_succeeded",
            new Dictionary<string, string>
            {
                ["scr_subscription_id"] = subscription.Id.ToString(),
                ["stripe_checkout_session_id"] = "cs_same_payment",
                ["stripe_subscription_id"] = "sub_same_payment",
                ["stripe_payment_status"] = "paid",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _transactionRepo
            .GetByGatewayTransactionIdAsync(
                "stripe:checkout_session:cs_same_payment",
                Arg.Any<CancellationToken>()
            )
            .Returns(new PaymentTransaction { Id = Guid.NewGuid() });
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _transactionRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentTransaction>(), Arg.Any<CancellationToken>());
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_MissingMetadata_ReturnsSuccessGracefully()
    {
        // Arrange - no subscription ID in metadata (not our checkout)
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>()
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert - still returns 200 to Stripe (no retry)
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_InvalidatesFeatureCacheOnActivation()
    {
        // Arrange
        var subscription = new SubscriptionBuilder().PendingPayment().Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = subscription.Id.ToString() }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert - feature cache invalidated for permission grant
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    [Fact]
    public async Task Handle_DirectCheckoutCompleted_ProvisionsTenantExactlyOnce()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var encryptedTenantId = "enc_tenant";
        var encryptedSubscriptionId = "enc_subscription";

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
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithId(subscriptionId)
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();

        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_direct",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["stripe_customer_id"] = "cus_direct",
                ["stripe_subscription_id"] = "sub_direct",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            },
            rawJson: "{\"customer_email\":\"buyer@example.com\",\"api_key\":\"sk_test_secret_should_not_persist\"}"
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
                Arg.Any<string?>(),
                Arg.Any<string>(),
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
                    "buyer",
                    "buyer@example.com",
                    "https://app.test/setup",
                    encryptedSubscriptionId
                )
            );
        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pendingSession.Status.Should().Be("Completed");
        pendingSession.TenantId.Should().Be(encryptedTenantId);
        subscription.GatewayCustomerId.Should().Be("cus_direct");
        subscription.GatewaySubscriptionId.Should().Be("sub_direct");
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        await _tenantProvisioner
            .Received(1)
            .ProvisionAsync(
                "Buyer Co",
                $"signup-{pendingSessionId:N}",
                "buyer@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Is<string?>(s =>
                    s != null && s.StartsWith("Direct Stripe checkout pending session")
                ),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            );
        await _transactionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(t =>
                    t.TenantId == tenantId
                    && t.GatewayTransactionId == "stripe:checkout_session:cs_direct"
                    && t.GatewayCustomerId == "cus_direct"
                    && t.Status == TransactionStatus.Succeeded
                    && t.GatewayResponse != null
                    && t.GatewayResponse.Contains("event_id=evt_")
                    && t.GatewayResponse.Contains("checkout_session_id=cs_direct")
                    && !t.GatewayResponse.Contains("buyer@example.com")
                    && !t.GatewayResponse.Contains("sk_test_secret")
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_DuplicateStripeEvent_ReturnsSuccessWithoutSideEffects()
    {
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = Guid.NewGuid().ToString() }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _stripeEventLogRepo
            .GetByEventIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(
                new StripeEventLog
                {
                    Id = Guid.NewGuid(),
                    StripeEventId = verification.EventId,
                    EventType = verification.EventType,
                    Status = "Completed",
                    AttemptCount = 2,
                }
            );

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _stripeEventLogRepo.DidNotReceive().Update(Arg.Any<StripeEventLog>());
        await _subscriptionRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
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
    public async Task Handle_ProcessingStripeEvent_ReturnsFailureSoStripeRetries()
    {
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = Guid.NewGuid().ToString() }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _stripeEventLogRepo
            .GetByEventIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(
                new StripeEventLog
                {
                    Id = Guid.NewGuid(),
                    StripeEventId = verification.EventId,
                    EventType = verification.EventType,
                    Status = "Processing",
                    ProcessedAt = DateTime.UtcNow,
                }
            );

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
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
    public async Task Handle_FailedStripeEvent_RetriesSideEffects()
    {
        var subscription = new SubscriptionBuilder().PendingPayment().Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = subscription.Id.ToString() }
        );
        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "Failed",
            AttemptCount = 2,
            ProcessedAt = DateTime.UtcNow.AddMinutes(-1),
        };

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _stripeEventLogRepo
            .GetByEventIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(eventLog);
        _stripeEventLogRepo
            .TryClaimForRetryAsync(
                verification.EventId,
                Arg.Any<DateTime>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        eventLog.Status.Should().Be("Completed");
        eventLog.AttemptCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_RecoveryPendingClaimLost_ReturnsRetryableResultWithoutPaymentEffects()
    {
        var subscription = new SubscriptionBuilder().PendingPayment().Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = subscription.Id.ToString() }
        );
        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "RecoveryPending",
            AttemptCount = 4,
            ProcessedAt = DateTime.UtcNow.AddMinutes(-1),
        };

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _stripeEventLogRepo
            .GetByEventIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(eventLog);
        _stripeEventLogRepo
            .TryClaimForRetryAsync(
                verification.EventId,
                Arg.Any<DateTime>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
        await _subscriptionRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RecoveryPendingStripeEvent_RetriesSideEffects()
    {
        var subscription = new SubscriptionBuilder().PendingPayment().Build();
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = subscription.Id.ToString() }
        );
        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "RecoveryPending",
            AttemptCount = 4,
            ProcessedAt = DateTime.UtcNow.AddMinutes(-1),
        };

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _stripeEventLogRepo
            .GetByEventIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(eventLog);
        _stripeEventLogRepo
            .TryClaimForRetryAsync(
                verification.EventId,
                Arg.Any<DateTime>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _subscriptionRepo
            .GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        eventLog.Status.Should().Be("Completed");
        eventLog.AttemptCount.Should().Be(5);
    }

    [Fact]
    public async Task Handle_DirectCheckoutPaidAfterLocalExpiry_StillProvisions()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var encryptedTenantId = "enc_tenant";
        var encryptedSubscriptionId = "enc_subscription";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_late_paid",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "late@example.com",
            CompanyName = "Late Paid Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-5),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithId(subscriptionId)
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();

        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_late_paid",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
                Arg.Any<string?>(),
                "late@example.com",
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
                    "late",
                    "late@example.com",
                    "https://app.test/setup",
                    encryptedSubscriptionId
                )
            );
        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pendingSession.Status.Should().Be("Completed");
        pendingSession.Notes.Should().BeNull();
        await _tenantProvisioner
            .Received(1)
            .ProvisionAsync(
                Arg.Any<string>(),
                $"signup-{pendingSessionId:N}",
                "late@example.com",
                encryptedEditionId,
                "Monthly",
                "USD",
                Arg.Any<string?>(),
                49.99m,
                "USD",
                Arg.Any<CancellationToken>(),
                true
            );
    }

    [Fact]
    public async Task Handle_DirectCheckoutMissingStoredSessionId_AttachesSignedWebhookSession()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var encryptedTenantId = "enc_tenant";
        var encryptedSubscriptionId = "enc_subscription";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = string.Empty,
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "attach@example.com",
            CompanyName = "Attach Co",
            Status = "Pending",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithId(subscriptionId)
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();

        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_attached",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
                Arg.Any<string?>(),
                "attach@example.com",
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
                    "attach",
                    "attach@example.com",
                    "https://app.test/setup",
                    encryptedSubscriptionId
                )
            );
        _subscriptionRepo
            .GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pendingSession.SessionId.Should().Be("cs_attached");
        pendingSession.Status.Should().Be("Completed");
    }

    [Fact]
    public async Task Handle_DirectCheckoutProvisionerRecoveredTenant_CompletesFromActiveSubscription()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var encryptedTenantId = "enc_tenant";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_existing_tenant",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "existing@example.com",
            CompanyName = "Existing Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();
        subscription.Currency = Currency.USD;
        subscription.Type = SubscriptionType.Monthly;

        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_existing_tenant",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["stripe_customer_id"] = "cus_existing",
                ["stripe_subscription_id"] = "sub_existing",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
                "Existing Co",
                $"signup-{pendingSessionId:N}",
                "existing@example.com",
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
                    "existing@example.com",
                    string.Empty,
                    SubscriptionId: null,
                    EditionAssignmentError: "Existing tenant recovered; subscription lookup required."
                )
            );
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pendingSession.TenantId.Should().Be(encryptedTenantId);
        pendingSession.Status.Should().Be("Completed");
        subscription.GatewayCustomerId.Should().Be("cus_existing");
        subscription.GatewaySubscriptionId.Should().Be("sub_existing");
    }

    [Fact]
    public async Task Handle_DirectCheckoutProcessingWithTenant_CompletesWithoutReprovisioning()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var encryptedTenantId = "enc_tenant";

        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_recover",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "recover@example.com",
            CompanyName = "Recover Co",
            Status = "Processing",
            TenantId = encryptedTenantId,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };

        var subscription = new SubscriptionBuilder()
            .WithTenant(tenantId)
            .WithEdition(editionId)
            .WithAmount(49.99m)
            .Active()
            .Build();
        subscription.Currency = Currency.USD;
        subscription.Type = SubscriptionType.Monthly;

        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_recover",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["stripe_customer_id"] = "cus_recover",
                ["stripe_subscription_id"] = "sub_recover",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
        _subscriptionRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(subscription);

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pendingSession.Status.Should().Be("Completed");
        subscription.GatewayCustomerId.Should().Be("cus_recover");
        subscription.GatewaySubscriptionId.Should().Be("sub_recover");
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
    public async Task Handle_DirectCheckoutProvisioningThrows_MarksEventRecoveryPendingAndRetriesLater()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_retry_recovery",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_retry_recovery",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );
        StripeEventLog? updatedEventLog = null;

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
                Arg.Any<string?>(),
                Arg.Any<string>(),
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
                Task.FromException<TenantProvisionResult>(
                    new InvalidOperationException("Identity DB unavailable")
                )
            );
        _stripeEventLogRepo
            .When(x => x.Update(Arg.Any<StripeEventLog>()))
            .Do(call => updatedEventLog = call.Arg<StripeEventLog>());

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Billing.DirectCheckoutRecoveryPending");
        pendingSession.Status.Should().Be("RecoveryPending");
        updatedEventLog!.Status.Should().Be("RecoveryPending");
    }

    [Fact]
    public async Task Handle_DirectCheckoutTenantCreatedWithoutSubscription_MarksRecoveryPending()
    {
        var pendingSessionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        const string encryptedEditionId = "enc_edition";
        const string encryptedTenantId = "enc_tenant";
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_partial_tenant",
            EditionId = encryptedEditionId,
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            CompanyName = "Buyer Co",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["scr_edition_id"] = encryptedEditionId,
                ["scr_billing_cycle"] = "Monthly",
                ["scr_currency"] = "USD",
                ["stripe_checkout_session_id"] = "cs_partial_tenant",
                ["stripe_payment_status"] = "paid",
                ["stripe_session_mode"] = "subscription",
                ["amount_total"] = "49.99",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );
        StripeEventLog? updatedEventLog = null;

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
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
        _stripeEventLogRepo
            .When(x => x.Update(Arg.Any<StripeEventLog>()))
            .Do(call => updatedEventLog = call.Arg<StripeEventLog>());

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Billing.DirectCheckoutRecoveryPending");
        pendingSession.Status.Should().Be("RecoveryPending");
        pendingSession.TenantId.Should().Be(encryptedTenantId);
        updatedEventLog!.Status.Should().Be("RecoveryPending");
    }

    [Fact]
    public async Task Handle_DirectCheckoutSessionMismatch_MarksRequiresReviewWithoutProvisioning()
    {
        var pendingSessionId = Guid.NewGuid();
        var pendingSession = new PendingSignupSession
        {
            Id = pendingSessionId,
            SessionId = "cs_expected",
            EditionId = "enc_edition",
            BillingCycle = "Monthly",
            Currency = "USD",
            ContactEmail = "buyer@example.com",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string>
            {
                ["scr_checkout_flow"] = StripeMetadataKeys.DirectSignupFlow,
                ["scr_pending_signup_session_id"] = pendingSessionId.ToString(),
                ["stripe_checkout_session_id"] = "cs_wrong",
                ["stripe_payment_status"] = "paid",
                ["stripe_event_created_utc"] = DateTime.UtcNow.ToString("O"),
            }
        );
        StripeEventLog? updatedEventLog = null;

        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _pendingSignupSessionRepo
            .GetByIdAsync(pendingSessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);
        _stripeEventLogRepo
            .When(x => x.Update(Arg.Any<StripeEventLog>()))
            .Do(call => updatedEventLog = call.Arg<StripeEventLog>());

        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Billing.DirectCheckoutFulfillmentFailed");
        pendingSession.Status.Should().Be("Failed");
        updatedEventLog!.Status.Should().Be("RequiresReview");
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

    // ---------------------------------------------------------------
    //  3. invoice.paid
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_InvoicePaid_CreatesInvoiceAndTransaction()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_renew")
            .WithAmount(29.99m)
            .Build();

        var verification = CreateVerification(
            "invoice.paid",
            new Dictionary<string, string>
            {
                ["stripe_invoice_id"] = "in_paid_001",
                ["stripe_subscription_id"] = "sub_renew",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_renew", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _invoiceRepo
            .Received(1)
            .AddAsync(
                Arg.Is<Invoice>(i =>
                    i.Status == InvoiceStatus.Paid && i.TenantId == subscription.TenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _transactionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentTransaction>(t => t.Status == TransactionStatus.Succeeded),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_InvoicePaid_DuplicateSkipped()
    {
        // Arrange - invoice already processed
        var verification = CreateVerification(
            "invoice.paid",
            new Dictionary<string, string>
            {
                ["stripe_invoice_id"] = "in_dup",
                ["stripe_subscription_id"] = "sub_x",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _invoiceRepo
            .GetByStripeInvoiceIdAsync("in_dup", Arg.Any<CancellationToken>())
            .Returns(new Invoice { Id = Guid.NewGuid() });

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _subscriptionRepo
            .DidNotReceive()
            .GetByGatewaySubscriptionIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InvoicePaid_RestoresPastDueToActive()
    {
        // Arrange - subscription was PastDue, payment succeeded
        var subscription = new SubscriptionBuilder()
            .PastDue()
            .WithGatewaySubscriptionId("sub_recovery")
            .Build();

        var verification = CreateVerification(
            "invoice.paid",
            new Dictionary<string, string>
            {
                ["stripe_invoice_id"] = "in_recovery",
                ["stripe_subscription_id"] = "sub_recovery",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_recovery", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.GracePeriodEndsAt.Should().BeNull();
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    // ---------------------------------------------------------------
    //  4. invoice.payment_failed
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_PaymentFailed_TransitionsActiveToPastDue()
    {
        // Arrange
        var edition = new EditionBuilder().WithGracePeriod(14).Build();
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_fail")
            .WithEditionNav(edition)
            .Build();

        var verification = CreateVerification(
            "invoice.payment_failed",
            new Dictionary<string, string>
            {
                ["stripe_invoice_id"] = "in_fail_001",
                ["stripe_subscription_id"] = "sub_fail",
                ["failure_reason"] = "card_declined",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_fail", Arg.Any<CancellationToken>())
            .Returns(subscription);
        _editionRepo.GetByIdAsync(edition.Id, Arg.Any<CancellationToken>()).Returns(edition);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.PastDue);
        subscription
            .GracePeriodEndsAt.Should()
            .BeCloseTo(DateTime.UtcNow.AddDays(14), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Handle_PaymentFailed_SendsDunningEmail()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_dunning")
            .Build();

        var verification = CreateVerification(
            "invoice.payment_failed",
            new Dictionary<string, string>
            {
                ["stripe_invoice_id"] = "in_dunning",
                ["stripe_subscription_id"] = "sub_dunning",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_dunning", Arg.Any<CancellationToken>())
            .Returns(subscription);
        _tenantInfoResolver
            .GetByIdAsync(subscription.TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(subscription.TenantId, "TestTenant", "TST"));
        _contactResolver
            .ResolveAsync(subscription.TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantUserContact("admin@test.com", "Test User", "TestTenant", "TST"));
        _urlResolver
            .GetTenantUrlAsync(
                subscription.TenantId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("https://test.com/billing");

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert - dunning email sent
        await _emailSender
            .Received(1)
            .SendEmailAsync(
                "admin@test.com",
                Arg.Is<string>(s => s.Contains("Payment Failed")),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ---------------------------------------------------------------
    //  5. customer.subscription.deleted
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_SubscriptionDeleted_CancelsAndRevokesPermissions()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_cancel")
            .Build();

        var verification = CreateVerification(
            "customer.subscription.deleted",
            new Dictionary<string, string> { ["stripe_subscription_id"] = "sub_cancel" }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_cancel", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        subscription.IsActive.Should().BeFalse();
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    [Fact]
    public async Task Handle_SubscriptionDeleted_AlreadyCanceled_NoOp()
    {
        // Arrange - already canceled
        var subscription = new SubscriptionBuilder()
            .Canceled()
            .WithGatewaySubscriptionId("sub_already_canceled")
            .Build();

        var verification = CreateVerification(
            "customer.subscription.deleted",
            new Dictionary<string, string> { ["stripe_subscription_id"] = "sub_already_canceled" }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_already_canceled", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert - no domain state change; only event-log registration/completion saves
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------
    //  6. customer.subscription.updated
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_SubscriptionUpdated_PastDue_TransitionsCorrectly()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_update")
            .Build();

        var verification = CreateVerification(
            "customer.subscription.updated",
            new Dictionary<string, string>
            {
                ["stripe_subscription_id"] = "sub_update",
                ["stripe_status"] = "past_due",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_update", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.PastDue);
        subscription.IsActive.Should().BeTrue(); // Still accessible during grace
    }

    [Fact]
    public async Task Handle_SubscriptionUpdated_Unpaid_SuspendsSubscription()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .PastDue()
            .WithGatewaySubscriptionId("sub_unpaid")
            .Build();

        var verification = CreateVerification(
            "customer.subscription.updated",
            new Dictionary<string, string>
            {
                ["stripe_subscription_id"] = "sub_unpaid",
                ["stripe_status"] = "unpaid",
            }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByGatewaySubscriptionIdAsync("sub_unpaid", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Suspended);
        subscription.IsActive.Should().BeFalse();
    }

    // ---------------------------------------------------------------
    //  7. Unknown event type
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_UnknownEventType_ReturnsSuccessWithoutProcessing()
    {
        // Arrange
        var verification = CreateVerification("account.updated", new Dictionary<string, string>());
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------
    //  8. Exception resilience
    // ---------------------------------------------------------------

    [Fact]
    public async Task Handle_HandlerException_ReturnsFailureSoStripeRetries()
    {
        // Arrange - simulate unhandled exception in checkout handler
        var verification = CreateVerification(
            "checkout.session.completed",
            new Dictionary<string, string> { ["scr_subscription_id"] = Guid.NewGuid().ToString() }
        );
        _paymentGateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<TenantSubscription?>(
                    new InvalidOperationException("DB connection lost")
                )
            );

        // Act
        var result = await _sut.Handle(
            new ProcessStripeWebhookCommand(ValidPayload, ValidSignature),
            CancellationToken.None
        );

        // Assert - transient processing failures must be retried by Stripe.
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.ProcessingFailed");
    }

    // ---------------------------------------------------------------
    //  Helpers
    // ---------------------------------------------------------------

    private static WebhookVerificationResult CreateVerification(
        string eventType,
        Dictionary<string, string> metadata,
        string? rawJson = null
    )
    {
        return new WebhookVerificationResult
        {
            IsValid = true,
            EventType = eventType,
            EventId = $"evt_{Guid.NewGuid():N}",
            RawJson = rawJson ?? "{}",
            Metadata = metadata,
        };
    }
}
