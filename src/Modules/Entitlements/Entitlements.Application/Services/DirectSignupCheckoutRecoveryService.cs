// FILE-EXCEPTION: file length
using System.Globalization;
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
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Services;

/// <summary>
/// Server-side recovery path for paid direct signup checkout sessions missed by webhook delivery.
/// </summary>
public sealed class DirectSignupCheckoutRecoveryService(
    ISubscriptionRepository subscriptionRepo,
    IInvoiceRepository invoiceRepo,
    IPaymentTransactionRepository transactionRepo,
    IEditionRepository editionRepo,
    IEditionPriceRepository editionPriceRepo,
    IPendingSignupSessionRepository pendingSignupSessionRepo,
    ITenantProvisioner tenantProvisioner,
    IEntitlementsUnitOfWork unitOfWork,
    IPublisher publisher,
    IFeatureCache featureCache,
    IIdEncryptionService enc,
    IOptions<BrandingSettings> branding,
    ILogger<DirectSignupCheckoutRecoveryService> logger,
    IFeatureOverrideRepository? overrideRepo = null,
    IFeatureRepository? featureRepo = null
) : IDirectSignupCheckoutRecoveryService
{
    private readonly BrandingSettings _branding = branding.Value;

    public async Task<Result> RecoverPaidSessionAsync(
        PendingSignupSession pendingSession,
        GatewayCheckoutSessionInfo gatewaySession,
        bool retryProcessingWithoutTenant,
        CancellationToken ct = default
    )
    {
        if (string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            return Result.Success();

        if (
            !string.Equals(gatewaySession.Status, "complete", StringComparison.OrdinalIgnoreCase)
            || !IsPaid(gatewaySession.PaymentStatus)
        )
            return Result.Success();

        if (string.IsNullOrWhiteSpace(gatewaySession.SessionId))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Gateway checkout session ID was missing during recovery.",
                ct
            );
        }

        if (string.IsNullOrWhiteSpace(pendingSession.SessionId))
        {
            pendingSession.SessionId = gatewaySession.SessionId;
            logger.LogWarning(
                "Pending signup recovery attached missing gateway session ID. PendingSessionId={PendingSessionId}, GatewaySessionId={GatewaySessionId}",
                pendingSession.Id,
                gatewaySession.SessionId
            );
        }
        else if (
            !string.Equals(
                pendingSession.SessionId,
                gatewaySession.SessionId,
                StringComparison.Ordinal
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Gateway checkout session ID did not match the pending session during recovery.",
                ct
            );
        }

        var metadata = BuildRecoveryMetadata(gatewaySession);
        var gatewayType = ResolveGatewayType(pendingSession, metadata);
        metadata["payment_gateway"] = gatewayType.ToString();
        if (
            !Enum.TryParse<PaymentGatewayType>(
                pendingSession.PaymentGateway,
                ignoreCase: true,
                out var expectedGateway
            )
            || expectedGateway is not (PaymentGatewayType.Stripe or PaymentGatewayType.Paymob)
            || gatewayType != expectedGateway
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout gateway did not match the pending session.",
                ct
            );
        }
        var metadataPrefix = _branding.MetricsPrefix;
        var metadataFlow = GetMetadataValue(
            metadata,
            StripeMetadataKeys.CheckoutFlow(metadataPrefix),
            "checkoutFlow",
            "flow"
        );
        var metadataPendingSessionId = GetMetadataValue(
            metadata,
            StripeMetadataKeys.PendingSignupSessionId(metadataPrefix),
            "pendingSessionId",
            "pending_session_id"
        );
        var metadataEditionId = GetMetadataValue(
            metadata,
            StripeMetadataKeys.EditionId(metadataPrefix),
            "editionId"
        );
        var metadataBillingCycle = GetMetadataValue(
            metadata,
            StripeMetadataKeys.BillingCycle(metadataPrefix),
            "billingCycle"
        );
        var metadataCurrency = GetMetadataValue(
            metadata,
            StripeMetadataKeys.Currency(metadataPrefix),
            "currency"
        );

        if (
            !string.Equals(
                metadataFlow,
                StripeMetadataKeys.DirectSignupFlow,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout was not marked as a direct signup flow.",
                ct
            );
        }

        if (
            !Guid.TryParse(metadataPendingSessionId, out var parsedPendingSessionId)
            || parsedPendingSessionId != pendingSession.Id
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout pending-session metadata did not match the pending session.",
                ct
            );
        }

        if (!string.Equals(metadataEditionId, pendingSession.EditionId, StringComparison.Ordinal))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout edition metadata did not match the pending session.",
                ct
            );
        }

        if (
            !string.Equals(
                metadataBillingCycle,
                pendingSession.BillingCycle,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout billing cycle metadata did not match the pending session.",
                ct
            );
        }

        if (
            !string.Equals(
                metadataCurrency,
                pendingSession.Currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout currency metadata did not match the pending session.",
                ct
            );
        }

        if (
            !string.IsNullOrWhiteSpace(gatewaySession.Currency)
            && !string.Equals(
                gatewaySession.Currency,
                pendingSession.Currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout gateway currency did not match the pending session.",
                ct
            );
        }

        var editionId = enc.TryDecrypt(pendingSession.EditionId);
        if (editionId is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session edition ID could not be decrypted during recovery.",
                ct
            );
        }

        if (
            !Enum.TryParse<Currency>(pendingSession.Currency, ignoreCase: true, out var currency)
            || !Enum.TryParse<BillingCycle>(
                pendingSession.BillingCycle,
                ignoreCase: true,
                out var billingCycle
            )
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session currency or billing cycle was invalid during recovery.",
                ct
            );
        }

        var editionPrice = await editionPriceRepo.GetAsync(
            editionId.Value,
            currency,
            billingCycle,
            ct
        );
        if (editionPrice is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "No server-side price was configured for recovered pending session.",
                ct
            );
        }

        if (
            gatewaySession.AmountTotal is null
            || Math.Abs(gatewaySession.AmountTotal.Value - editionPrice.Amount) > 0.01m
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Recovered checkout amount did not match the server-side price.",
                ct
            );
        }

        if (string.Equals(pendingSession.Status, "Processing", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(pendingSession.TenantId))
            {
                return await CompleteRecoveredDirectSignupAsync(
                    pendingSession,
                    editionId.Value,
                    billingCycle,
                    currency,
                    gatewaySession.AmountTotal.Value,
                    metadata,
                    gatewaySession,
                    ct
                );
            }

            if (!retryProcessingWithoutTenant)
            {
                return Error.Problem(
                    "Billing.DirectCheckoutAlreadyProcessing",
                    "Direct signup checkout fulfillment is already in progress; retry later."
                );
            }
        }

        pendingSession.Status = "Processing";
        pendingSession.Notes =
            "Paid checkout detected by recovery job; attempting automatic fulfillment.";
        pendingSignupSessionRepo.Update(pendingSession);
        await unitOfWork.SaveChangesAsync(ct);

        TenantProvisionResult provision;
        try
        {
            provision = await tenantProvisioner.ProvisionAsync(
                name: ResolveTenantName(pendingSession),
                code: ResolveDirectSignupCode(pendingSession.Id),
                adminEmail: pendingSession.ContactEmail,
                encryptedEditionId: pendingSession.EditionId,
                subscriptionType: ToSubscriptionType(billingCycle).ToString(),
                currency: currency.ToString(),
                description: $"Recovered direct {gatewayType} checkout pending session {pendingSession.Id}",
                negotiatedAmount: editionPrice.Amount,
                negotiatedCurrency: currency.ToString(),
                ct: ct,
                skipPayment: true
            );
        }
        catch (Exception ex)
        {
            return await MarkRecoveryPendingAsync(
                pendingSession,
                $"Tenant provisioning failed during paid checkout recovery: {SanitizeFailure(ex.Message)}",
                ct
            );
        }

        if (
            string.IsNullOrWhiteSpace(provision.SubscriptionId)
            && !string.IsNullOrWhiteSpace(provision.TenantId)
        )
        {
            pendingSession.TenantId = provision.TenantId;
            pendingSignupSessionRepo.Update(pendingSession);
            await unitOfWork.SaveChangesAsync(ct);

            return await CompleteRecoveredDirectSignupAsync(
                pendingSession,
                editionId.Value,
                billingCycle,
                currency,
                gatewaySession.AmountTotal.Value,
                metadata,
                gatewaySession,
                ct
            );
        }

        if (
            !string.IsNullOrWhiteSpace(provision.EditionAssignmentError)
            || string.IsNullOrWhiteSpace(provision.SubscriptionId)
        )
        {
            pendingSession.TenantId = provision.TenantId;
            return await MarkRecoveryPendingAsync(
                pendingSession,
                "Tenant was created but edition assignment failed during paid checkout recovery.",
                ct
            );
        }

        var tenantId = enc.TryDecrypt(provision.TenantId);
        var subscriptionId = enc.TryDecrypt(provision.SubscriptionId);
        if (tenantId is null || subscriptionId is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await MarkRecoveryPendingAsync(
                pendingSession,
                "Provisioned tenant or subscription ID could not be decrypted during paid checkout recovery.",
                ct
            );
        }

        pendingSession.TenantId = provision.TenantId;
        pendingSignupSessionRepo.Update(pendingSession);
        await unitOfWork.SaveChangesAsync(ct);

        var subscription = await subscriptionRepo.GetByIdAsync(subscriptionId.Value, ct);
        if (subscription is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await MarkRecoveryPendingAsync(
                pendingSession,
                "Provisioned subscription was not found during paid checkout recovery.",
                ct
            );
        }

        await CompleteSubscriptionAsync(
            pendingSession,
            subscription,
            gatewaySession.AmountTotal.Value,
            metadata,
            gatewaySession,
            ct
        );

        logger.LogCritical(
            "Automatically recovered paid direct signup checkout. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}, GatewaySessionId={GatewaySessionId}",
            pendingSession.Id,
            subscription.TenantId,
            subscription.Id,
            gatewaySession.SessionId
        );

        return Result.Success();
    }

    private async Task<Result> CompleteRecoveredDirectSignupAsync(
        PendingSignupSession pendingSession,
        Guid editionId,
        BillingCycle billingCycle,
        Currency currency,
        decimal amountTotal,
        Dictionary<string, string> metadata,
        GatewayCheckoutSessionInfo gatewaySession,
        CancellationToken ct
    )
    {
        var encryptedTenantId = pendingSession.TenantId;
        if (string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session did not have a tenant reference during recovery.",
                ct
            );
        }

        var tenantId = enc.TryDecrypt(encryptedTenantId);
        if (tenantId is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session had an invalid tenant reference during recovery.",
                ct
            );
        }

        var subscription = await subscriptionRepo.GetActiveBaseAsync(tenantId.Value, ct);
        if (subscription is null)
        {
            return await MarkRecoveryPendingAsync(
                pendingSession,
                "Processing pending session had a tenant reference but no active subscription during recovery.",
                ct
            );
        }

        if (
            subscription.EditionId != editionId
            || subscription.Currency != currency
            || subscription.Type != ToSubscriptionType(billingCycle)
        )
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session subscription did not match recovered checkout.",
                ct
            );
        }

        await CompleteSubscriptionAsync(
            pendingSession,
            subscription,
            amountTotal,
            metadata,
            gatewaySession,
            ct
        );

        logger.LogCritical(
            "Recovered paid direct signup checkout from existing tenant. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}, GatewaySessionId={GatewaySessionId}",
            pendingSession.Id,
            subscription.TenantId,
            subscription.Id,
            gatewaySession.SessionId
        );

        return Result.Success();
    }

    private async Task CompleteSubscriptionAsync(
        PendingSignupSession pendingSession,
        TenantSubscription subscription,
        decimal amountTotal,
        Dictionary<string, string> metadata,
        GatewayCheckoutSessionInfo gatewaySession,
        CancellationToken ct
    )
    {
        var gatewayType = ResolveGatewayType(pendingSession, metadata);
        subscription.PaymentGateway = gatewayType;
        subscription.GatewayCustomerId = GetMetadataValue(
            metadata,
            "gateway_customer_id",
            "stripe_customer_id",
            "paymob_card_token"
        );
        subscription.GatewaySubscriptionId = GetMetadataValue(
            metadata,
            "gateway_subscription_id",
            "stripe_subscription_id",
            "paymob_order_id"
        );
        subscription.GatewayCheckoutSessionId = null;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        subscriptionRepo.Update(subscription);

        var sessionMode = GetMetadataValue(metadata, "gateway_session_mode", "stripe_session_mode")
            ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await GetOrCreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                amountTotal,
                ct
            );
            invoice.PaidAt = DateTime.UtcNow;

            await CreateTransactionIfMissingAsync(
                invoice,
                subscription.TenantId,
                TransactionStatus.Succeeded,
                metadata,
                gatewaySession,
                ct
            );

            await publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: GetMetadataValue(
                            metadata,
                            "gateway_payment_intent_id",
                            "stripe_payment_intent_id",
                            "paymob_transaction_id"
                        ),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await CreateStandaloneTransactionIfMissingAsync(
                subscription.TenantId,
                TransactionStatus.Succeeded,
                amountTotal,
                metadata,
                gatewaySession,
                ct
            );
        }

        featureCache.InvalidateTenant(subscription.TenantId);
        await PublishSubscriptionChangedAsync(subscription, "Active", ct);

        pendingSession.Status = "Completed";
        pendingSession.TenantId ??= enc.Encrypt(subscription.TenantId);
        pendingSession.StripePaymentIntentId = GetMetadataValue(
            metadata,
            "gateway_payment_intent_id",
            "stripe_payment_intent_id",
            "paymob_transaction_id"
        );
        pendingSession.PaymentGateway = gatewayType.ToString();
        pendingSession.Notes = null;
        pendingSignupSessionRepo.Update(pendingSession);

        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Invoice> GetOrCreateInvoiceAsync(
        TenantSubscription subscription,
        InvoiceStatus status,
        string? stripeInvoiceId,
        decimal gatewayActualTotal,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(stripeInvoiceId))
        {
            var existing = await invoiceRepo.GetByStripeInvoiceIdAsync(stripeInvoiceId, ct);
            if (existing is not null)
                return existing;
        }

        var seq = await invoiceRepo.GetNextSequenceNumberAsync(ct);
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{seq:D5}";
        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            InvoiceNumber = invoiceNumber,
            Currency = subscription.Currency,
            SubTotal = gatewayActualTotal,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            Total = Math.Max(0m, gatewayActualTotal),
            Status = status,
            BillingCycle = BillingCycleHelper.ToBillingCycle(subscription.Type),
            StripeInvoiceId = stripeInvoiceId,
            LineItems = new List<InvoiceLineItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = subscription.TenantId,
                    Description =
                        $"{subscription.Edition?.Name ?? "Subscription"} - {subscription.Type}",
                    Quantity = 1,
                    UnitPrice = gatewayActualTotal,
                    Total = gatewayActualTotal,
                },
            },
        };

        await invoiceRepo.AddAsync(invoice, ct);
        return invoice;
    }

    private async Task CreateTransactionIfMissingAsync(
        Invoice invoice,
        Guid tenantId,
        TransactionStatus status,
        Dictionary<string, string> metadata,
        GatewayCheckoutSessionInfo gatewaySession,
        CancellationToken ct
    )
    {
        var gatewayTransactionId = ResolveRecoveryTransactionId(gatewaySession);
        if (
            await transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return;

        await transactionRepo.AddAsync(
            new PaymentTransaction
            {
                Id = Guid.NewGuid(),
                InvoiceId = invoice.Id,
                TenantId = tenantId,
                Gateway = ResolveGatewayType(null, metadata),
                GatewayTransactionId = gatewayTransactionId,
                GatewayCustomerId = GetMetadataValue(
                    metadata,
                    "gateway_customer_id",
                    "stripe_customer_id",
                    "paymob_card_token"
                ),
                Amount = invoice.Total,
                Currency = invoice.Currency,
                Status = status,
                GatewayResponse = BuildRecoveryGatewayResponse(gatewaySession),
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );
    }

    private async Task CreateStandaloneTransactionIfMissingAsync(
        Guid tenantId,
        TransactionStatus status,
        decimal amount,
        Dictionary<string, string> metadata,
        GatewayCheckoutSessionInfo gatewaySession,
        CancellationToken ct
    )
    {
        var gatewayTransactionId = ResolveRecoveryTransactionId(gatewaySession);
        if (
            await transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return;

        var currencyStr = metadata.GetValueOrDefault("currency") ?? "usd";
        _ = Enum.TryParse<Currency>(currencyStr, ignoreCase: true, out var parsedCurrency);
        if (parsedCurrency == 0)
            parsedCurrency = Currency.USD;

        await transactionRepo.AddAsync(
            new PaymentTransaction
            {
                Id = Guid.NewGuid(),
                InvoiceId = null,
                TenantId = tenantId,
                Gateway = ResolveGatewayType(null, metadata),
                GatewayTransactionId = gatewayTransactionId,
                GatewayCustomerId = GetMetadataValue(
                    metadata,
                    "gateway_customer_id",
                    "stripe_customer_id",
                    "paymob_card_token"
                ),
                Amount = amount,
                Currency = parsedCurrency,
                Status = status,
                GatewayResponse = BuildRecoveryGatewayResponse(gatewaySession),
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );
    }

    private async Task PublishSubscriptionChangedAsync(
        TenantSubscription subscription,
        string status,
        CancellationToken ct
    )
    {
        var snapshot = await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
            subscription.TenantId,
            subscriptionRepo,
            editionRepo,
            overrideRepo,
            featureRepo,
            fallbackSubscription: subscription,
            ct: ct
        );

        await publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: subscription.TenantId,
                    EditionId: snapshot.BaseEditionId ?? subscription.EditionId,
                    EditionName: snapshot.BaseEditionName,
                    EndDate: snapshot.BaseEndDate ?? subscription.EndDate,
                    EffectiveFeatures: snapshot.EffectiveFeatures,
                    SubscriptionStatus: status
                )
            ),
            ct
        );
    }

    private async Task<Result> FailPendingSignupSessionAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    )
    {
        pendingSession.Status = "Failed";
        pendingSession.Notes = SanitizeFailure(reason);
        pendingSignupSessionRepo.Update(pendingSession);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogError(
            "Direct signup checkout recovery failed. PendingSessionId={PendingSessionId}, Reason={Reason}",
            pendingSession.Id,
            pendingSession.Notes
        );

        return Error.Problem(
            "Billing.DirectCheckoutRecoveryFailed",
            "Direct signup checkout recovery failed and requires review."
        );
    }

    private async Task<Result> MarkRecoveryPendingAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    )
    {
        pendingSession.Status = "RecoveryPending";
        pendingSession.Notes = SanitizeFailure(reason);
        pendingSignupSessionRepo.Update(pendingSession);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogCritical(
            "Direct signup checkout recovery is pending retry. PendingSessionId={PendingSessionId}, Reason={Reason}",
            pendingSession.Id,
            pendingSession.Notes
        );

        return Error.Problem(
            "Billing.DirectCheckoutRecoveryPending",
            "Direct signup checkout recovery is pending retry."
        );
    }

    private static Dictionary<string, string> BuildRecoveryMetadata(
        GatewayCheckoutSessionInfo gatewaySession
    )
    {
        var metadata = new Dictionary<string, string>(gatewaySession.Metadata);

        PutIfNotEmpty(metadata, "stripe_checkout_session_id", gatewaySession.SessionId);
        PutIfNotEmpty(metadata, "gateway_checkout_session_id", gatewaySession.SessionId);
        PutIfNotEmpty(metadata, "stripe_session_mode", gatewaySession.Mode);
        PutIfNotEmpty(metadata, "gateway_session_mode", gatewaySession.Mode);
        PutIfNotEmpty(metadata, "stripe_payment_status", gatewaySession.PaymentStatus);
        PutIfNotEmpty(metadata, "gateway_payment_status", gatewaySession.PaymentStatus);
        PutIfNotEmpty(metadata, "currency", gatewaySession.Currency);
        PutIfNotEmpty(metadata, "stripe_customer_id", gatewaySession.GatewayCustomerId);
        PutIfNotEmpty(metadata, "gateway_customer_id", gatewaySession.GatewayCustomerId);
        PutIfNotEmpty(metadata, "stripe_subscription_id", gatewaySession.GatewaySubscriptionId);
        PutIfNotEmpty(metadata, "gateway_subscription_id", gatewaySession.GatewaySubscriptionId);
        PutIfNotEmpty(metadata, "stripe_payment_intent_id", gatewaySession.GatewayPaymentIntentId);
        PutIfNotEmpty(metadata, "gateway_payment_intent_id", gatewaySession.GatewayPaymentIntentId);
        PutIfNotEmpty(metadata, "stripe_invoice_id", gatewaySession.GatewayInvoiceId);
        PutIfNotEmpty(metadata, "gateway_invoice_id", gatewaySession.GatewayInvoiceId);

        if (gatewaySession.AmountTotal.HasValue)
        {
            metadata["amount_total"] = gatewaySession.AmountTotal.Value.ToString(
                "F2",
                CultureInfo.InvariantCulture
            );
        }

        if (gatewaySession.AmountDiscount.HasValue)
        {
            metadata["amount_discount"] = gatewaySession.AmountDiscount.Value.ToString(
                "F2",
                CultureInfo.InvariantCulture
            );
        }

        return metadata;
    }

    private static void PutIfNotEmpty(
        Dictionary<string, string> metadata,
        string key,
        string? value
    )
    {
        if (!string.IsNullOrWhiteSpace(value))
            metadata[key] = value;
    }

    private static PaymentGatewayType ResolveGatewayType(
        PendingSignupSession? pendingSession,
        IReadOnlyDictionary<string, string> metadata
    )
    {
        var rawGateway = GetMetadataValue(metadata, "payment_gateway", "gateway");
        if (
            !string.IsNullOrWhiteSpace(rawGateway)
            && Enum.TryParse<PaymentGatewayType>(
                rawGateway,
                ignoreCase: true,
                out var gatewayFromMetadata
            )
        )
        {
            return gatewayFromMetadata;
        }

        if (
            !string.IsNullOrWhiteSpace(pendingSession?.PaymentGateway)
            && Enum.TryParse<PaymentGatewayType>(
                pendingSession.PaymentGateway,
                ignoreCase: true,
                out var gatewayFromSession
            )
        )
        {
            return gatewayFromSession;
        }

        return PaymentGatewayType.Stripe;
    }

    private static string? GetMetadataValue(
        IReadOnlyDictionary<string, string> metadata,
        string key,
        params string[] fallbacks
    )
    {
        if (metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;

        foreach (var fallback in fallbacks)
        {
            if (metadata.TryGetValue(fallback, out value) && !string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }

    private static bool IsPaid(string? paymentStatus) =>
        string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
        || string.Equals(paymentStatus, "no_payment_required", StringComparison.OrdinalIgnoreCase);

    private static string ResolveTenantName(PendingSignupSession pendingSession)
    {
        var name = string.IsNullOrWhiteSpace(pendingSession.CompanyName)
            ? pendingSession.ContactEmail.Split('@')[0]
            : pendingSession.CompanyName.Trim();

        return name.Length <= 200 ? name : name[..200];
    }

    private static string ResolveDirectSignupCode(Guid pendingSessionId) =>
        $"signup-{pendingSessionId:N}";

    private static SubscriptionType ToSubscriptionType(BillingCycle billingCycle) =>
        billingCycle switch
        {
            BillingCycle.Monthly => SubscriptionType.Monthly,
            BillingCycle.Yearly => SubscriptionType.Yearly,
            BillingCycle.Lifetime => SubscriptionType.Lifetime,
            _ => SubscriptionType.Monthly,
        };

    private static string ResolveRecoveryTransactionId(GatewayCheckoutSessionInfo gatewaySession) =>
        StripeWebhookTransactionIds.Resolve(gatewaySession);

    private static string BuildRecoveryGatewayResponse(GatewayCheckoutSessionInfo gatewaySession)
    {
        var response =
            $"recovered_checkout_session={gatewaySession.SessionId};status={gatewaySession.Status};payment_status={gatewaySession.PaymentStatus}";
        return response.Length <= 3900 ? response : response[..3900];
    }

    private static string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message.Replace("\r", " ").Replace("\n", " ").Trim();

        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }
}
