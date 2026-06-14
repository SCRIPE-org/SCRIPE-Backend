using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;

using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using FluentAssertions;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Builders;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for ProcessStripeWebhookCommandHandler — the single most critical handler
/// in the billing engine. Covers all 7 event types + edge cases.
/// </summary>
public class ProcessStripeWebhookCommandHandlerTests
{
    // ── Mocks ──
    private readonly IPaymentGateway _paymentGateway = Substitute.For<IPaymentGateway>();
    private readonly ISubscriptionRepository _subscriptionRepo = Substitute.For<ISubscriptionRepository>();
    private readonly IInvoiceRepository _invoiceRepo = Substitute.For<IInvoiceRepository>();
    private readonly IPaymentTransactionRepository _transactionRepo = Substitute.For<IPaymentTransactionRepository>();
    private readonly IEditionRepository _editionRepo = Substitute.For<IEditionRepository>();
    private readonly IUserSubscriptionRepository _userSubRepo = Substitute.For<IUserSubscriptionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantAdminEmailResolver _contactResolver = Substitute.For<ITenantAdminEmailResolver>();
    private readonly ITenantInfoResolver _tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
    private readonly ITenantUrlResolver _urlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly IDunningNotificationRepository _dunningRepo = Substitute.For<IDunningNotificationRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger =
        Substitute.For<ILogger<ProcessStripeWebhookCommandHandler>>();

    private readonly ProcessStripeWebhookCommandHandler _sut;

    private const string ValidPayload = "{}";
    private const string ValidSignature = "t=123,v1=abc";

    public ProcessStripeWebhookCommandHandlerTests()
    {
        var brandingOptions = Options.Create(new BrandingSettings { MetricsPrefix = "scr" });
        _invoiceRepo.GetNextSequenceNumberAsync(Arg.Any<CancellationToken>()).Returns(1);

        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);

        _sut = new ProcessStripeWebhookCommandHandler(
            _paymentGateway, _subscriptionRepo, _invoiceRepo, _transactionRepo,
            _editionRepo, _userSubRepo, _unitOfWork, _publisher, _featureCache,
            _emailSender, _contactResolver, _tenantInfoResolver, _urlResolver,
            _dunningRepo, _enc, brandingOptions, _logger);
    }

    // ═══════════════════════════════════════════════════════════════
    //  1. Signature Verification
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_InvalidSignature_ReturnsFailure()
    {
        // Arrange
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.InvalidSignature");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ═══════════════════════════════════════════════════════════════
    //  2. checkout.session.completed
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_CheckoutCompleted_ActivatesSubscription()
    {
        // Arrange
        var subscription = new SubscriptionBuilder().PendingPayment().WithAmount(49.99m).Build();
        var verification = CreateVerification("checkout.session.completed", new Dictionary<string, string>
        {
            ["scr_subscription_id"] = subscription.Id.ToString(),
            ["stripe_customer_id"] = "cus_test",
            ["stripe_subscription_id"] = "sub_test",
            ["stripe_session_mode"] = "payment",
        });

        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.IsActive.Should().BeTrue();
        subscription.GatewayCustomerId.Should().Be("cus_test");
        subscription.GatewaySubscriptionId.Should().Be("sub_test");
        await _invoiceRepo.Received(1).AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_SkipsAlreadyProcessedEvent()
    {
        // Arrange — transaction already exists (idempotency)
        var verification = CreateVerification("checkout.session.completed", new Dictionary<string, string>
        {
            ["scr_subscription_id"] = Guid.NewGuid().ToString(),
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _transactionRepo.GetByGatewayTransactionIdAsync(verification.EventId, Arg.Any<CancellationToken>())
            .Returns(new PaymentTransaction { Id = Guid.NewGuid() });

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _subscriptionRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_MissingMetadata_ReturnsSuccessGracefully()
    {
        // Arrange — no subscription ID in metadata (not our checkout)
        var verification = CreateVerification("checkout.session.completed", new Dictionary<string, string>());
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert — still returns 200 to Stripe (no retry)
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CheckoutCompleted_InvalidatesFeatureCacheOnActivation()
    {
        // Arrange
        var subscription = new SubscriptionBuilder().PendingPayment().Build();
        var verification = CreateVerification("checkout.session.completed", new Dictionary<string, string>
        {
            ["scr_subscription_id"] = subscription.Id.ToString(),
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByIdAsync(subscription.Id, Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert — feature cache invalidated for permission grant
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    // ═══════════════════════════════════════════════════════════════
    //  3. invoice.paid
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_InvoicePaid_CreatesInvoiceAndTransaction()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_renew")
            .WithAmount(29.99m)
            .Build();

        var verification = CreateVerification("invoice.paid", new Dictionary<string, string>
        {
            ["stripe_invoice_id"] = "in_paid_001",
            ["stripe_subscription_id"] = "sub_renew",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_renew", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _invoiceRepo.Received(1).AddAsync(
            Arg.Is<Invoice>(i => i.Status == InvoiceStatus.Paid && i.TenantId == subscription.TenantId),
            Arg.Any<CancellationToken>());
        await _transactionRepo.Received(1).AddAsync(
            Arg.Is<PaymentTransaction>(t => t.Status == TransactionStatus.Succeeded),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InvoicePaid_DuplicateSkipped()
    {
        // Arrange — invoice already processed
        var verification = CreateVerification("invoice.paid", new Dictionary<string, string>
        {
            ["stripe_invoice_id"] = "in_dup",
            ["stripe_subscription_id"] = "sub_x",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _invoiceRepo.GetByStripeInvoiceIdAsync("in_dup", Arg.Any<CancellationToken>())
            .Returns(new Invoice { Id = Guid.NewGuid() });

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _subscriptionRepo.DidNotReceive().GetByGatewaySubscriptionIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InvoicePaid_RestoresPastDueToActive()
    {
        // Arrange — subscription was PastDue, payment succeeded
        var subscription = new SubscriptionBuilder()
            .PastDue()
            .WithGatewaySubscriptionId("sub_recovery")
            .Build();

        var verification = CreateVerification("invoice.paid", new Dictionary<string, string>
        {
            ["stripe_invoice_id"] = "in_recovery",
            ["stripe_subscription_id"] = "sub_recovery",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_recovery", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        subscription.GracePeriodEndsAt.Should().BeNull();
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    // ═══════════════════════════════════════════════════════════════
    //  4. invoice.payment_failed
    // ═══════════════════════════════════════════════════════════════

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

        var verification = CreateVerification("invoice.payment_failed", new Dictionary<string, string>
        {
            ["stripe_invoice_id"] = "in_fail_001",
            ["stripe_subscription_id"] = "sub_fail",
            ["failure_reason"] = "card_declined",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_fail", Arg.Any<CancellationToken>())
            .Returns(subscription);
        _editionRepo.GetByIdAsync(edition.Id, Arg.Any<CancellationToken>())
            .Returns(edition);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.PastDue);
        subscription.GracePeriodEndsAt.Should().BeCloseTo(DateTime.UtcNow.AddDays(14), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Handle_PaymentFailed_SendsDunningEmail()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_dunning")
            .Build();

        var verification = CreateVerification("invoice.payment_failed", new Dictionary<string, string>
        {
            ["stripe_invoice_id"] = "in_dunning",
            ["stripe_subscription_id"] = "sub_dunning",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_dunning", Arg.Any<CancellationToken>())
            .Returns(subscription);
        _tenantInfoResolver.GetByIdAsync(subscription.TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(subscription.TenantId, "TestTenant", "TST"));
        _contactResolver.ResolveAsync(subscription.TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantAdminContact("admin@test.com", "Test Admin", "TestTenant", "TST"));
        _urlResolver.GetTenantUrlAsync(subscription.TenantId, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("https://test.com/billing");

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert — dunning email sent
        await _emailSender.Received(1).SendEmailAsync(
            "admin@test.com",
            Arg.Is<string>(s => s.Contains("Payment Failed")),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    // ═══════════════════════════════════════════════════════════════
    //  5. customer.subscription.deleted
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_SubscriptionDeleted_CancelsAndRevokesPermissions()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_cancel")
            .Build();

        var verification = CreateVerification("customer.subscription.deleted", new Dictionary<string, string>
        {
            ["stripe_subscription_id"] = "sub_cancel",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_cancel", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Canceled);
        subscription.IsActive.Should().BeFalse();
        _featureCache.Received(1).InvalidateTenant(subscription.TenantId);
    }

    [Fact]
    public async Task Handle_SubscriptionDeleted_AlreadyCanceled_NoOp()
    {
        // Arrange — already canceled
        var subscription = new SubscriptionBuilder()
            .Canceled()
            .WithGatewaySubscriptionId("sub_already_canceled")
            .Build();

        var verification = CreateVerification("customer.subscription.deleted", new Dictionary<string, string>
        {
            ["stripe_subscription_id"] = "sub_already_canceled",
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_already_canceled", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert — no state change, no save
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ═══════════════════════════════════════════════════════════════
    //  6. customer.subscription.updated
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_SubscriptionUpdated_PastDue_TransitionsCorrectly()
    {
        // Arrange
        var subscription = new SubscriptionBuilder()
            .Active()
            .WithGatewaySubscriptionId("sub_update")
            .Build();

        var rawJson = "{\"data\":{\"object\":{\"status\":\"past_due\"}}}";
        var verification = CreateVerification("customer.subscription.updated", new Dictionary<string, string>
        {
            ["stripe_subscription_id"] = "sub_update",
        }, rawJson: rawJson);
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_update", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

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

        var rawJson = "{\"data\":{\"object\":{\"status\":\"unpaid\"}}}";
        var verification = CreateVerification("customer.subscription.updated", new Dictionary<string, string>
        {
            ["stripe_subscription_id"] = "sub_unpaid",
        }, rawJson: rawJson);
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByGatewaySubscriptionIdAsync("sub_unpaid", Arg.Any<CancellationToken>())
            .Returns(subscription);

        // Act
        await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        subscription.Status.Should().Be(SubscriptionStatus.Suspended);
        subscription.IsActive.Should().BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════
    //  7. Unknown event type
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_UnknownEventType_ReturnsSuccessWithoutProcessing()
    {
        // Arrange
        var verification = CreateVerification("account.updated", new Dictionary<string, string>());
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ═══════════════════════════════════════════════════════════════
    //  8. Exception resilience
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Handle_HandlerException_ReturnsSuccessToPreventStripeRetry()
    {
        // Arrange — simulate unhandled exception in checkout handler
        var verification = CreateVerification("checkout.session.completed", new Dictionary<string, string>
        {
            ["scr_subscription_id"] = Guid.NewGuid().ToString(),
        });
        _paymentGateway.VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification);
        _subscriptionRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<TenantSubscription?>(new InvalidOperationException("DB connection lost")));

        // Act
        var result = await _sut.Handle(new ProcessStripeWebhookCommand(ValidPayload, ValidSignature), CancellationToken.None);

        // Assert — MUST return success to prevent infinite Stripe retries
        result.IsSuccess.Should().BeTrue();
    }

    // ═══════════════════════════════════════════════════════════════
    //  Helpers
    // ═══════════════════════════════════════════════════════════════

    private static WebhookVerificationResult CreateVerification(
        string eventType,
        Dictionary<string, string> metadata,
        string? rawJson = null)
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
