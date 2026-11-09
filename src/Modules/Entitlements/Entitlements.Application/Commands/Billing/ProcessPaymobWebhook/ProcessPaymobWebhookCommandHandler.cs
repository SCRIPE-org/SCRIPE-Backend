// FILE-EXCEPTION: file length
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;

/// <summary>
/// Handles incoming Paymob transaction callbacks.
/// Responsibilities of THIS handler:
///   1. Extract tenant context from merchant_order_id / payment_key_claims
///   2. Verify HMAC-SHA512 signature
///   3. Check idempotency (delegate to orchestrator)
///   4. Route event type to orchestrator methods
///   5. Save paymob_card_token to TenantSubscription for recurring billing
///
/// All subscription lifecycle logic is handled by IWebhookOrchestrator.
///
/// NOTE: Paymob does not manage subscriptions natively.
///   Initial payment  → ActivateTenantSubscriptionAsync (context: InitialCheckout)
///   Recurring charge → RecordTenantRecurringPaymentAsync (from PaymobRecurringBillingJob)
///   These are distinguished by checking subscription.Status == PendingPayment.
///
/// Supported events:
///   paymob.transaction.success  → Activate or record recurring payment
///   paymob.transaction.failed   → Record failed transaction
///   paymob.transaction.refunded → Record refund
///   paymob.transaction.voided   → Record void as failed
/// </summary>
public sealed class ProcessPaymobWebhookCommandHandler
    : IRequestHandler<ProcessPaymobWebhookCommand, Result>
{
    private readonly IServiceProvider _services;
    private readonly IWebhookOrchestrator _orchestrator;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IPaymobEventLogRepository _paymobEventLogRepo;
    private readonly IDirectSignupCheckoutRecoveryService _directSignupRecovery;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ITenantPaymentGatewayContext _tenantGatewayContext;
    private readonly IIdEncryptionService _encryptionService;
    private readonly ILogger<ProcessPaymobWebhookCommandHandler> _logger;

    public ProcessPaymobWebhookCommandHandler(
        IServiceProvider services,
        IWebhookOrchestrator orchestrator,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IPaymobEventLogRepository paymobEventLogRepo,
        IDirectSignupCheckoutRecoveryService directSignupRecovery,
        IEntitlementsUnitOfWork unitOfWork,
        ITenantPaymentGatewayContext tenantGatewayContext,
        IIdEncryptionService encryptionService,
        ILogger<ProcessPaymobWebhookCommandHandler> logger
    )
    {
        _services = services;
        _orchestrator = orchestrator;
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _paymobEventLogRepo = paymobEventLogRepo;
        _directSignupRecovery = directSignupRecovery;
        _unitOfWork = unitOfWork;
        _tenantGatewayContext = tenantGatewayContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessPaymobWebhookCommand request, CancellationToken ct)
    {
        var tenantId = ExtractTenantIdFromPayload(request.Payload);
        if (tenantId.HasValue)
        {
            var tenantGatewayRepo = _services.GetService<ITenantPaymentGatewayRepository>();
            if (tenantGatewayRepo is not null)
            {
                var tenantGateways = await tenantGatewayRepo.GetByTenantAsync(tenantId.Value, ct);
                var paymobGateway = tenantGateways.FirstOrDefault(g =>
                    g.Gateway == PaymentGatewayType.Paymob && g.IsEnabled
                );
                if (paymobGateway is not null)
                {
                    try
                    {
                        var apiKey = !string.IsNullOrEmpty(paymobGateway.EncryptedApiKey)
                            ? _encryptionService.DecryptString(paymobGateway.EncryptedApiKey)
                            : "";
                        var secretKey = !string.IsNullOrEmpty(paymobGateway.EncryptedSecretKey)
                            ? _encryptionService.DecryptString(paymobGateway.EncryptedSecretKey)
                            : "";
                        var webhookSecret = !string.IsNullOrEmpty(
                            paymobGateway.EncryptedWebhookSecret
                        )
                            ? _encryptionService.DecryptString(paymobGateway.EncryptedWebhookSecret)
                            : "";

                        _tenantGatewayContext.SetOverride(
                            paymobGateway.Gateway,
                            apiKey,
                            secretKey,
                            webhookSecret
                        );
                    }
                    catch (Exception ex) when (ex is CryptographicException or FormatException)
                    {
                        // A stale key rotation or corrupted row must not crash webhook processing —
                        // fall back to platform defaults; HMAC verification below will then fail
                        // cleanly (controlled Result.Failure) instead of throwing here.
                        _logger.LogWarning(
                            ex,
                            "Paymob webhook: failed to decrypt tenant-scoped gateway credentials for Tenant {TenantId}; falling back to platform defaults",
                            tenantId.Value
                        );
                    }
                }
            }
        }

        WebhookVerificationResult verification;
        try
        {
            var gateway = _services.GetRequiredKeyedService<IPaymentGateway>("Paymob");
            verification = await gateway.VerifyWebhookAsync(
                request.Payload,
                request.HmacSignature,
                ct
            );
        }
        finally
        {
            _tenantGatewayContext.Clear();
        }

        if (!verification.IsValid)
        {
            _logger.LogWarning("Paymob webhook HMAC verification failed");
            return Result.Failure(
                Error.Validation("Webhook.InvalidSignature", "Invalid Paymob webhook signature")
            );
        }

        if (tenantId.HasValue)
        {
            _logger.LogInformation(
                "Paymob webhook verified with tenant-scoped HMAC. TenantId={TenantId}",
                tenantId.Value
            );
        }

        if (string.IsNullOrWhiteSpace(verification.EventId))
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidEvent",
                    "Verified Paymob callback did not contain a transaction ID."
                )
            );
        }

        var registration = await TryRegisterPaymobEventAsync(verification, ct);
        if (registration.Status == PaymobEventRegistrationStatus.DuplicateTerminal)
            return Result.Success();

        if (registration.Status == PaymobEventRegistrationStatus.AlreadyProcessing)
        {
            return Error.Problem(
                "Webhook.EventAlreadyProcessing",
                "Paymob event is already being processed; retry later."
            );
        }

        var eventLog = registration.EventLog!;

        _logger.LogInformation(
            "Paymob webhook received. EventType={EventType}, TransactionId={TransactionId}",
            verification.EventType,
            verification.EventId
        );

        try
        {
            var result = verification.EventType switch
            {
                "paymob.transaction.success" => await HandleTransactionSuccess(
                    verification,
                    tenantId,
                    ct
                ),
                "paymob.transaction.failed" => await HandleTransactionFailed(
                    verification,
                    tenantId,
                    ct
                ),
                "paymob.transaction.refunded" => await HandleTransactionRefunded(
                    verification,
                    tenantId,
                    ct
                ),
                "paymob.transaction.voided" => await HandleTransactionVoided(
                    verification,
                    tenantId,
                    ct
                ),
                _ => HandleUnknownEvent(verification),
            };

            eventLog.Status = ResolveEventStatus(verification.EventType, result);
            eventLog.ErrorMessage = result.IsFailure ? SanitizeFailure(result.Error.Message) : null;
            eventLog.ProcessedAt = DateTime.UtcNow;
            _paymobEventLogRepo.Update(eventLog);
            await _unitOfWork.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            eventLog.Status = "Failed";
            eventLog.ErrorMessage = SanitizeFailure(ex.Message);
            eventLog.ProcessedAt = DateTime.UtcNow;
            _paymobEventLogRepo.Update(eventLog);

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (Exception saveEx)
            {
                _logger.LogError(
                    saveEx,
                    "Failed to persist Paymob event failure state. EventKey={EventKey}",
                    eventLog.PaymobEventId
                );
            }

            _logger.LogError(
                ex,
                "Paymob webhook processing failed. EventType={EventType}, TransactionId={TransactionId}",
                verification.EventType,
                verification.EventId
            );
            return Result.Failure(
                Error.Problem(
                    "Webhook.ProcessingFailed",
                    "Paymob webhook processing failed; retry is required."
                )
            );
        }
    }

    private async Task<Result> HandleTransactionSuccess(
        WebhookVerificationResult evt,
        Guid? expectedTenantId,
        CancellationToken ct
    )
    {
        var merchantOrderId = evt.Metadata.GetValueOrDefault("merchant_order_id", "");
        if (
            !TryParsePaymentDetails(
                evt,
                allowZero: false,
                out var amount,
                out var currencyEnum,
                out var currency
            )
        )
        {
            return Error.Validation(
                "Webhook.InvalidPaymentData",
                "Verified Paymob callback contained invalid amount or currency."
            );
        }

        var paymobOrderId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");

        var directSignupSession = await FindDirectSignupSessionAsync(
            paymobOrderId,
            merchantOrderId,
            ct
        );
        if (directSignupSession is not null)
        {
            return await HandleDirectSignupSuccessAsync(
                directSignupSession,
                evt,
                paymobOrderId,
                amount,
                currency,
                ct
            );
        }

        // Find subscription by merchant_order_id (our Guid)
        TenantSubscription? subscription = null;
        if (Guid.TryParse(merchantOrderId, out var subId))
            subscription = await _subscriptionRepo.GetByIdAsync(subId, ct);

        if (
            expectedTenantId.HasValue
            && (subscription is null || subscription.TenantId != expectedTenantId.Value)
        )
        {
            return InvalidTenantContext(evt.EventId);
        }

        // Save paymob_card_token for future recurring billing (Phase 4)
        var cardToken = evt.Metadata.GetValueOrDefault("paymob_card_token", "");
        if (
            subscription is not null
            && !string.IsNullOrEmpty(cardToken)
            && subscription.GatewayCustomerId != cardToken
        )
        {
            subscription.GatewayCustomerId = cardToken;
            subscription.GatewaySubscriptionId = evt.Metadata.GetValueOrDefault(
                "paymob_order_id",
                ""
            );
            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Saved Paymob card token for Tenant {TenantId}",
                subscription.TenantId
            );
        }

        // Determine context: PendingPayment → initial checkout activation; Active → recurring recorded by job
        if (subscription is not null && subscription.Status == SubscriptionStatus.PendingPayment)
        {
            return await _orchestrator.ActivateTenantSubscriptionAsync(
                subscriptionId: subscription.Id,
                gateway: PaymentGatewayType.Paymob,
                gatewayCustomerId: cardToken,
                gatewaySubscriptionId: evt.Metadata.GetValueOrDefault("paymob_order_id", ""),
                amount: amount,
                currency: currencyEnum,
                gatewayTransactionId: evt.EventId,
                ct
            );
        }

        // Recurring or standalone — just record the payment
        return await _orchestrator.RecordTenantRecurringPaymentAsync(
            gatewaySubscriptionId: subscription?.GatewaySubscriptionId ?? merchantOrderId,
            gateway: PaymentGatewayType.Paymob,
            gatewayTransactionId: evt.EventId,
            amount: amount,
            currency: currencyEnum,
            ct
        );
    }

    private async Task<Result> HandleTransactionFailed(
        WebhookVerificationResult evt,
        Guid? expectedTenantId,
        CancellationToken ct
    )
    {
        if (!TryParsePaymentDetails(evt, allowZero: true, out var amount, out var currency, out _))
        {
            return Error.Validation(
                "Webhook.InvalidPaymentData",
                "Verified Paymob callback contained invalid amount or currency."
            );
        }

        var merchantOrderId = evt.Metadata.GetValueOrDefault("merchant_order_id", "");
        var paymobOrderId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");
        var directSignupSession = await FindDirectSignupSessionAsync(
            paymobOrderId,
            merchantOrderId,
            ct
        );
        if (directSignupSession is not null)
        {
            if (IsProtectedPaidState(directSignupSession.Status))
            {
                _logger.LogWarning(
                    "Ignoring out-of-order Paymob failure for protected direct signup state. PendingSessionId={PendingSessionId}, Status={Status}, TransactionId={TransactionId}",
                    directSignupSession.Id,
                    directSignupSession.Status,
                    evt.EventId
                );
                return Result.Success();
            }

            directSignupSession.Status = "Failed";
            directSignupSession.Notes = "Paymob checkout payment failed before provisioning.";
            _pendingSignupSessionRepo.Update(directSignupSession);
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }

        if (expectedTenantId.HasValue)
        {
            TenantSubscription? subscription = null;
            if (Guid.TryParse(merchantOrderId, out var subscriptionId))
                subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);

            if (subscription is null || subscription.TenantId != expectedTenantId.Value)
                return InvalidTenantContext(evt.EventId);
        }

        _logger.LogWarning("Paymob payment failed. TransactionId={TransactionId}", evt.EventId);
        return await _orchestrator.RecordTenantPaymentFailureAsync(
            merchantOrderId,
            PaymentGatewayType.Paymob,
            evt.EventId,
            amount,
            currency,
            "Paymob reported payment failure.",
            ct
        );
    }

    private async Task<Result> HandleTransactionRefunded(
        WebhookVerificationResult evt,
        Guid? expectedTenantId,
        CancellationToken ct
    )
    {
        if (!TryParsePaymentDetails(evt, allowZero: false, out var amount, out _, out _))
        {
            return Error.Validation(
                "Webhook.InvalidPaymentData",
                "Verified Paymob refund contained invalid amount or currency."
            );
        }

        var originalPayment = await _transactionRepo.GetByGatewayTransactionIdAsync(
            evt.EventId,
            ct
        );
        if (originalPayment is null)
        {
            return Error.Problem(
                "Billing.OriginalPaymentNotFound",
                "Paymob refund arrived before its original payment; retry is required."
            );
        }

        if (expectedTenantId.HasValue && originalPayment.TenantId != expectedTenantId.Value)
            return InvalidTenantContext(evt.EventId);

        return await _orchestrator.RecordTenantRefundAsync(
            evt.EventId,
            amount,
            PaymentGatewayType.Paymob,
            ct
        );
    }

    private async Task<Result> HandleTransactionVoided(
        WebhookVerificationResult evt,
        Guid? expectedTenantId,
        CancellationToken ct
    )
    {
        if (!TryParsePaymentDetails(evt, allowZero: true, out var amount, out var currency, out _))
        {
            return Error.Validation(
                "Webhook.InvalidPaymentData",
                "Verified Paymob void contained invalid amount or currency."
            );
        }

        var merchantOrderId = evt.Metadata.GetValueOrDefault("merchant_order_id", "");
        var paymobOrderId = evt.Metadata.GetValueOrDefault("paymob_order_id", "");
        var directSignupSession = await FindDirectSignupSessionAsync(
            paymobOrderId,
            merchantOrderId,
            ct
        );
        if (directSignupSession is not null && !IsProtectedPaidState(directSignupSession.Status))
        {
            directSignupSession.Status = "Failed";
            directSignupSession.Notes =
                "Paymob checkout authorization was voided before provisioning.";
            _pendingSignupSessionRepo.Update(directSignupSession);
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }

        var originalPayment = await _transactionRepo.GetByGatewayTransactionIdAsync(
            evt.EventId,
            ct
        );
        if (originalPayment is not null)
        {
            if (expectedTenantId.HasValue && originalPayment.TenantId != expectedTenantId.Value)
                return InvalidTenantContext(evt.EventId);

            return await _orchestrator.RecordTenantRefundAsync(
                evt.EventId,
                amount,
                PaymentGatewayType.Paymob,
                ct
            );
        }

        if (expectedTenantId.HasValue)
        {
            TenantSubscription? subscription = null;
            if (Guid.TryParse(merchantOrderId, out var subscriptionId))
                subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);

            if (subscription is null || subscription.TenantId != expectedTenantId.Value)
                return InvalidTenantContext(evt.EventId);
        }

        return await _orchestrator.RecordTenantPaymentFailureAsync(
            merchantOrderId,
            PaymentGatewayType.Paymob,
            evt.EventId,
            amount,
            currency,
            "Paymob reported payment authorization voided.",
            ct
        );
    }

    private static Result InvalidTenantContext(string transactionId) =>
        Error.Validation(
            "Webhook.InvalidTenantContext",
            $"Verified Paymob callback tenant context did not match transaction {transactionId}."
        );

    private static bool TryParsePaymentDetails(
        WebhookVerificationResult evt,
        bool allowZero,
        out decimal amount,
        out Currency currency,
        out string currencyCode
    )
    {
        amount = 0m;
        currency = default;
        currencyCode = evt.Metadata.GetValueOrDefault("currency", "").Trim().ToUpperInvariant();

        if (
            !long.TryParse(
                evt.Metadata.GetValueOrDefault("amount_cents", ""),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var amountInSmallestUnit
            )
            || amountInSmallestUnit < 0
            || (!allowZero && amountInSmallestUnit == 0)
            || !Enum.TryParse(currencyCode, ignoreCase: true, out currency)
            || !Enum.IsDefined(currency)
        )
        {
            return false;
        }

        amount = CurrencyHelper.FromSmallestUnit(amountInSmallestUnit, currencyCode);
        return true;
    }

    private static bool IsProtectedPaidState(string? status) =>
        status is not null
        && (
            status.Equals("Processing", StringComparison.OrdinalIgnoreCase)
            || status.Equals("RecoveryPending", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Completed", StringComparison.OrdinalIgnoreCase)
        );

    private Result HandleUnknownEvent(WebhookVerificationResult evt)
    {
        _logger.LogDebug("Ignoring unhandled Paymob event type: {EventType}", evt.EventType);
        return Result.Success();
    }

    private async Task<PendingSignupSession?> FindDirectSignupSessionAsync(
        string paymobOrderId,
        string merchantOrderId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(paymobOrderId))
            return null;

        var pendingSession = await _pendingSignupSessionRepo.GetBySessionIdAsync(paymobOrderId, ct);
        if (pendingSession is null)
            return null;

        if (
            !string.Equals(
                pendingSession.PaymentGateway,
                PaymentGatewayType.Paymob.ToString(),
                StringComparison.OrdinalIgnoreCase
            )
        )
            return null;

        if (
            !Guid.TryParse(merchantOrderId, out var merchantPendingSessionId)
            || merchantPendingSessionId != pendingSession.Id
        )
        {
            _logger.LogWarning(
                "Paymob direct signup webhook order mismatch. PendingSessionId={PendingSessionId}, PaymobOrderId={PaymobOrderId}",
                pendingSession.Id,
                paymobOrderId
            );
            return null;
        }

        return pendingSession;
    }

    private async Task<Result> HandleDirectSignupSuccessAsync(
        PendingSignupSession pendingSession,
        WebhookVerificationResult evt,
        string paymobOrderId,
        decimal amount,
        string currency,
        CancellationToken ct
    )
    {
        var metadata = new Dictionary<string, string>(evt.Metadata)
        {
            ["payment_gateway"] = PaymentGatewayType.Paymob.ToString(),
            ["checkoutFlow"] = StripeMetadataKeys.DirectSignupFlow,
            ["pendingSessionId"] = pendingSession.Id.ToString(),
            ["editionId"] = pendingSession.EditionId,
            ["billingCycle"] = pendingSession.BillingCycle,
            ["currency"] = pendingSession.Currency,
            ["gateway_payment_intent_id"] = evt.EventId,
            ["gateway_checkout_session_id"] = paymobOrderId,
            ["gateway_subscription_id"] = paymobOrderId,
        };

        if (
            evt.Metadata.TryGetValue("paymob_card_token", out var cardToken)
            && !string.IsNullOrWhiteSpace(cardToken)
        )
        {
            metadata["gateway_customer_id"] = cardToken;
        }

        var gatewaySession = new GatewayCheckoutSessionInfo
        {
            SessionId = paymobOrderId,
            Status = "complete",
            PaymentStatus = "paid",
            GatewayPaymentIntentId = evt.EventId,
            GatewaySubscriptionId = paymobOrderId,
            GatewayCustomerId = metadata.GetValueOrDefault("gateway_customer_id"),
            Mode = "payment",
            Currency = currency,
            AmountTotal = amount,
            Metadata = metadata,
        };

        return await _directSignupRecovery.RecoverPaidSessionAsync(
            pendingSession,
            gatewaySession,
            retryProcessingWithoutTenant: false,
            ct
        );
    }

    private async Task<PaymobEventRegistration> TryRegisterPaymobEventAsync(
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        var eventKey = BuildPaymobEventKey(verification);
        var existing = await _paymobEventLogRepo.GetByEventIdAsync(eventKey, ct);
        if (existing is not null)
        {
            if (
                string.Equals(existing.Status, "Failed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    existing.Status,
                    "RecoveryPending",
                    StringComparison.OrdinalIgnoreCase
                )
                || IsStaleProcessingEvent(existing)
            )
            {
                var previousStatus = existing.Status;
                var claimedAtUtc = DateTime.UtcNow;
                var safeMetadataJson = PaymobWebhookSafeMetadata.Serialize(verification.Metadata);
                var claimed = await _paymobEventLogRepo.TryClaimForRetryAsync(
                    eventKey,
                    claimedAtUtc.AddMinutes(-5),
                    safeMetadataJson,
                    claimedAtUtc,
                    ct
                );
                if (!claimed)
                {
                    _logger.LogWarning(
                        "Concurrent Paymob retry claim was lost. EventKey={EventKey}",
                        eventKey
                    );
                    return PaymobEventRegistration.AlreadyProcessing();
                }

                // Keep the tracked row aligned with the atomic update so the later terminal status
                // save writes the claimed attempt count and metadata instead of stale values.
                existing.Status = "Processing";
                existing.ErrorMessage = null;
                existing.SafeMetadataJson = safeMetadataJson;
                existing.AttemptCount = Math.Max(1, existing.AttemptCount) + 1;
                existing.ProcessedAt = claimedAtUtc;

                _logger.LogWarning(
                    "Retrying Paymob event. EventKey={EventKey}, PreviousStatus={Status}",
                    eventKey,
                    previousStatus
                );
                return PaymobEventRegistration.Accepted(existing);
            }

            if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Duplicate Paymob event is already processing. EventKey={EventKey}",
                    eventKey
                );
                return PaymobEventRegistration.AlreadyProcessing();
            }

            _logger.LogInformation(
                "Duplicate Paymob event skipped. EventKey={EventKey}, Status={Status}",
                eventKey,
                existing.Status
            );
            return PaymobEventRegistration.DuplicateTerminal();
        }

        var eventLog = new PaymobEventLog
        {
            Id = Guid.NewGuid(),
            PaymobEventId = eventKey,
            EventType = verification.EventType,
            Status = "Processing",
            AttemptCount = 1,
            SafeMetadataJson = PaymobWebhookSafeMetadata.Serialize(verification.Metadata),
            ProcessedAt = DateTime.UtcNow,
            IsActive = true,
        };

        try
        {
            await _paymobEventLogRepo.AddAsync(eventLog, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return PaymobEventRegistration.Accepted(eventLog);
        }
        catch (Exception ex)
        {
            try
            {
                existing = await _paymobEventLogRepo.GetByEventIdAsync(eventKey, ct);
                if (existing is not null)
                {
                    if (
                        string.Equals(
                            existing.Status,
                            "Processing",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        _logger.LogWarning(
                            "Concurrent duplicate Paymob event is already processing. EventKey={EventKey}",
                            eventKey
                        );
                        return PaymobEventRegistration.AlreadyProcessing();
                    }

                    _logger.LogInformation(
                        "Concurrent duplicate Paymob event skipped. EventKey={EventKey}, Status={Status}",
                        eventKey,
                        existing.Status
                    );
                    return PaymobEventRegistration.DuplicateTerminal();
                }
            }
            catch
            {
                // Preserve original durable registration failure.
            }

            _logger.LogError(
                ex,
                "Failed to durably register Paymob event before side effects. EventKey={EventKey}",
                eventKey
            );
            throw;
        }
    }

    private static string BuildPaymobEventKey(WebhookVerificationResult verification)
    {
        var rawKey =
            $"paymob:{verification.EventId.Trim()}:{verification.EventType.Trim().ToLowerInvariant()}";
        if (rawKey.Length <= 100)
            return rawKey;

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        return $"paymob:sha256:{Convert.ToHexStringLower(digest)}";
    }

    private static bool IsStaleProcessingEvent(PaymobEventLog eventLog) =>
        string.Equals(eventLog.Status, "Processing", StringComparison.OrdinalIgnoreCase)
        && eventLog.ProcessedAt < DateTime.UtcNow.AddMinutes(-5);

    private static string ResolveEventStatus(string eventType, Result result)
    {
        if (!result.IsFailure)
            return IsSupportedPaymobEvent(eventType) ? "Completed" : "Ignored";

        return result.Error.Code switch
        {
            "Billing.DirectCheckoutFulfillmentFailed" => "RequiresReview",
            "Billing.DirectCheckoutRecoveryFailed" => "RequiresReview",
            "Billing.DirectCheckoutRecoveryPending" => "RecoveryPending",
            "Billing.DirectCheckoutAlreadyProcessing" => "RecoveryPending",
            _ => "Failed",
        };
    }

    private static bool IsSupportedPaymobEvent(string eventType) =>
        eventType
            is "paymob.transaction.success"
                or "paymob.transaction.failed"
                or "paymob.transaction.refunded"
                or "paymob.transaction.voided";

    private static string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message.Replace("\r", " ").Replace("\n", " ").Trim();
        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }

    private enum PaymobEventRegistrationStatus
    {
        Accepted = 1,
        DuplicateTerminal = 2,
        AlreadyProcessing = 3,
    }

    private sealed record PaymobEventRegistration(
        PaymobEventRegistrationStatus Status,
        PaymobEventLog? EventLog
    )
    {
        public static PaymobEventRegistration Accepted(PaymobEventLog eventLog) =>
            new(PaymobEventRegistrationStatus.Accepted, eventLog);

        public static PaymobEventRegistration DuplicateTerminal() =>
            new(PaymobEventRegistrationStatus.DuplicateTerminal, null);

        public static PaymobEventRegistration AlreadyProcessing() =>
            new(PaymobEventRegistrationStatus.AlreadyProcessing, null);
    }

    private static Guid? ExtractTenantIdFromPayload(string payload)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(payload);
            var root = doc.RootElement;

            if (
                root.TryGetProperty("obj", out var obj)
                && obj.TryGetProperty("order", out var order)
                && order.TryGetProperty("merchant_order_id", out var moid)
            )
            {
                var moidStr = moid.GetString() ?? "";
                var separatorIdx = moidStr.LastIndexOf(':');
                if (separatorIdx < 0)
                    separatorIdx = moidStr.LastIndexOf("_T_", StringComparison.Ordinal);
                if (separatorIdx > 0)
                {
                    var candidate = moidStr.Contains("_T_")
                        ? moidStr[(moidStr.LastIndexOf("_T_", StringComparison.Ordinal) + 3)..]
                        : moidStr[(separatorIdx + 1)..];
                    if (Guid.TryParse(candidate, out var tid))
                        return tid;
                }
            }

            if (
                root.TryGetProperty("obj", out var obj2)
                && obj2.TryGetProperty("payment_key_claims", out var claims)
                && claims.TryGetProperty("extra", out var extra)
                && extra.ValueKind == System.Text.Json.JsonValueKind.Object
            )
            {
                foreach (var property in extra.EnumerateObject())
                {
                    if (
                        !property.Name.Equals("tenant_id", StringComparison.OrdinalIgnoreCase)
                        && !property.Name.Equals("tenantId", StringComparison.OrdinalIgnoreCase)
                        && !property.Name.EndsWith("_tenant_id", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        continue;
                    }

                    if (Guid.TryParse(property.Value.GetString(), out var tid))
                        return tid;
                }
            }
        }
        catch
        { /* Fall back to platform-level verification */
        }

        return null;
    }
}
