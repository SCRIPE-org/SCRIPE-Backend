using System.Net;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using Stripe;

namespace Entitlements.Infrastructure.Payment;

/// <summary>Normalized Stripe outcome for durable commission charging.</summary>
/// <summary>
/// Represents the CommissionStripeChargeOutcome type.
/// </summary>
public enum CommissionStripeChargeOutcome
{
    /// <summary>Stripe confirmed payment success.</summary>
    Succeeded = 1,

    /// <summary>Stripe conclusively declined or canceled payment.</summary>
    Declined = 2,

    /// <summary>Stripe outcome is pending or unavailable and requires reconciliation.</summary>
    Unknown = 3,
}

/// <summary>Sanitized result returned by the Stripe commission client.</summary>
/// <summary>
/// Represents the CommissionStripeChargeResult type.
/// </summary>
public sealed record CommissionStripeChargeResult(
    CommissionStripeChargeOutcome Outcome,
    string? PaymentIntentId,
    string? FailureReason
);

/// <summary>Stripe operations required by durable commission charging.</summary>
/// <summary>
/// Represents the ICommissionStripeChargeClient type.
/// </summary>
public interface ICommissionStripeChargeClient
{
    /// <summary>Creates or safely replays one idempotent off-session charge.</summary>
    Task<CommissionStripeChargeResult> ChargeAsync(
        Guid invoiceId,
        string invoiceNumber,
        Guid tenantId,
        decimal amount,
        Currency currency,
        string customerId,
        string idempotencyKey,
        int attemptSequence,
        CancellationToken cancellationToken = default
    );

    /// <summary>Reads a known PaymentIntent without initiating another charge.</summary>
    Task<CommissionStripeChargeResult> GetStatusAsync(
        string paymentIntentId,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Stripe client for off-session commission collection. Every create request carries a
/// stable idempotency key; transport failures remain unknown until read-back or same-key replay.
/// </summary>
public sealed class CommissionStripeChargeClient(ILogger<CommissionStripeChargeClient> logger)
    : ICommissionStripeChargeClient
{
    private const string FlowMetadataKey = "scripe_flow";
    private const string InvoiceMetadataKey = "scripe_commission_invoice_id";
    private const string InvoiceNumberMetadataKey = "scripe_commission_invoice_number";
    private const string TenantMetadataKey = "scripe_tenant_id";
    private const string AttemptMetadataKey = "scripe_attempt_sequence";

    /// <inheritdoc />
    public async Task<CommissionStripeChargeResult> ChargeAsync(
        Guid invoiceId,
        string invoiceNumber,
        Guid tenantId,
        decimal amount,
        Currency currency,
        string customerId,
        string idempotencyKey,
        int attemptSequence,
        CancellationToken cancellationToken = default
    )
    {
        var currencyCode = currency.ToString().ToLowerInvariant();
        var options = new PaymentIntentCreateOptions
        {
            Amount = CurrencyHelper.ToSmallestUnit(amount, currencyCode),
            Currency = currencyCode,
            Customer = customerId,
            Description = $"SCRIPE platform commission {invoiceNumber}",
            Metadata = new Dictionary<string, string>
            {
                [FlowMetadataKey] = "commission_auto_charge",
                [InvoiceMetadataKey] = invoiceId.ToString("N"),
                [InvoiceNumberMetadataKey] = invoiceNumber,
                [TenantMetadataKey] = tenantId.ToString("N"),
                [AttemptMetadataKey] = attemptSequence.ToString(),
            },
            OffSession = true,
            Confirm = true,
            AllowedPaymentMethodTypes = ["card"],
        };

        try
        {
            var paymentIntent = await new PaymentIntentService().CreateAsync(
                options,
                new RequestOptions { IdempotencyKey = idempotencyKey },
                cancellationToken: cancellationToken
            );
            return Map(paymentIntent);
        }
        catch (StripeException exception) when (IsConfirmedDecline(exception))
        {
            return new(
                CommissionStripeChargeOutcome.Declined,
                exception.StripeError?.PaymentIntent?.Id,
                SanitizeFailure(exception)
            );
        }
        catch (StripeException exception)
        {
            logger.LogWarning(
                "Stripe commission charge outcome uncertain. InvoiceId={InvoiceId}, StripeCode={StripeCode}",
                invoiceId,
                exception.StripeError?.Code
            );
            return new(
                CommissionStripeChargeOutcome.Unknown,
                exception.StripeError?.PaymentIntent?.Id,
                "Stripe charge outcome unavailable; reconciliation required."
            );
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(
                "Stripe commission charge transport outcome uncertain. InvoiceId={InvoiceId}",
                invoiceId
            );
            return new(
                CommissionStripeChargeOutcome.Unknown,
                null,
                "Stripe charge response unavailable; reconciliation required."
            );
        }
    }

    /// <inheritdoc />
    public async Task<CommissionStripeChargeResult> GetStatusAsync(
        string paymentIntentId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var paymentIntent = await new PaymentIntentService().GetAsync(
                paymentIntentId,
                cancellationToken: cancellationToken
            );
            return Map(paymentIntent);
        }
        catch (Exception exception)
            when (exception is StripeException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(
                "Stripe commission reconciliation unavailable. PaymentIntentId={PaymentIntentId}",
                paymentIntentId
            );
            return new(
                CommissionStripeChargeOutcome.Unknown,
                paymentIntentId,
                "Stripe payment status unavailable; reconciliation required."
            );
        }
    }

    private static CommissionStripeChargeResult Map(PaymentIntent paymentIntent) =>
        paymentIntent.Status switch
        {
            "succeeded" => new(CommissionStripeChargeOutcome.Succeeded, paymentIntent.Id, null),
            "canceled" or "requires_payment_method" => new(
                CommissionStripeChargeOutcome.Declined,
                paymentIntent.Id,
                SanitizeFailure(paymentIntent.LastPaymentError)
            ),
            _ => new(
                CommissionStripeChargeOutcome.Unknown,
                paymentIntent.Id,
                $"Stripe payment remains {paymentIntent.Status}; reconciliation required."
            ),
        };

    private static bool IsConfirmedDecline(StripeException exception) =>
        exception.HttpStatusCode == HttpStatusCode.PaymentRequired
        || string.Equals(
            exception.StripeError?.Type,
            "card_error",
            StringComparison.OrdinalIgnoreCase
        );

    private static string SanitizeFailure(StripeException exception) =>
        FirstNonEmpty(
            exception.StripeError?.DeclineCode,
            exception.StripeError?.Code,
            "Payment declined by Stripe."
        );

    private static string SanitizeFailure(StripeError? error) =>
        FirstNonEmpty(error?.DeclineCode, error?.Code, "Payment declined by Stripe.");

    private static string FirstNonEmpty(params string?[] values) =>
        values.First(value => !string.IsNullOrWhiteSpace(value))!;
}
