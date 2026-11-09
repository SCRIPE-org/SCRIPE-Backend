using Core.Application.Abstractions;
using Core.Application.Emails;
using Entitlements.Domain.Entities;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Infrastructure.Services;

/// <summary>Commission invoice notification type.</summary>
/// <summary>
/// Represents the CommissionInvoiceNotificationType type.
/// </summary>
public enum CommissionInvoiceNotificationType
{
    /// <summary>Invoice was created and remains payable.</summary>
    Created = 1,

    /// <summary>Payment was durably completed.</summary>
    Paid = 2,

    /// <summary>Retries were exhausted and invoice became overdue.</summary>
    Overdue = 3,
}

/// <summary>
/// Sends sanitized tenant-facing commission notifications. Delivery failure never changes
/// durable payment state and is logged for operational follow-up.
/// </summary>
public sealed class CommissionInvoiceNotificationService(
    ITenantAdminEmailResolver contactResolver,
    IEmailSender emailSender,
    ITenantUrlResolver urlResolver,
    ILogger<CommissionInvoiceNotificationService> logger
)
{
    /// <summary>Sends one commission invoice lifecycle notification.</summary>
    public async Task NotifyAsync(
        CommissionInvoiceNotificationType type,
        CommissionInvoice invoice,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var contact = await contactResolver.ResolveAsync(invoice.TenantId, cancellationToken);
            if (contact is null)
                return;

            var billingUrl = await urlResolver.GetTenantUrlAsync(
                invoice.TenantId,
                contact.TenantCode,
                "entitlements/commission-invoices",
                cancellationToken
            );
            var logoUrl = ScripeEmailTheme.LogoUrl(urlResolver.GetPlatformUrl(string.Empty));
            var (subject, body) = BuildMessage(
                type,
                contact.DisplayName,
                invoice,
                billingUrl,
                logoUrl
            );

            await emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(contact.Email, subject, body, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Commission invoice notification failed. InvoiceId={InvoiceId}, Type={Type}",
                invoice.Id,
                type
            );
        }
    }

    private static (string Subject, string Body) BuildMessage(
        CommissionInvoiceNotificationType type,
        string adminName,
        CommissionInvoice invoice,
        string billingUrl,
        string? logoUrl
    ) =>
        type switch
        {
            CommissionInvoiceNotificationType.Paid => (
                $"Commission invoice {invoice.InvoiceNumber} - payment confirmed",
                Page(
                    "Payment confirmed",
                    $"Commission invoice {invoice.InvoiceNumber}",
                    P($"Hi {Strong(adminName)},")
                        + P(
                            $"Your platform commission payment of {Em(FormatAmount(invoice))} has been collected successfully."
                        )
                        + Button(billingUrl, "View invoice details", EmailTone.Success),
                    logoUrl,
                    preheader: $"Commission invoice {invoice.InvoiceNumber} paid."
                )
            ),
            CommissionInvoiceNotificationType.Overdue => (
                $"Commission invoice {invoice.InvoiceNumber} - payment required",
                Page(
                    "Payment required",
                    "An overdue commission invoice requires attention",
                    P(
                        $"Your commission invoice {Strong(invoice.InvoiceNumber)} of {Em(FormatAmount(invoice))} remains unpaid."
                    )
                        + Callout(
                            $"Payment could not be confirmed after {invoice.AutoChargeAttempts} attempts. Contact support before retrying if your bank shows a charge.",
                            EmailTone.Danger
                        )
                        + Button(billingUrl, "Review invoice", EmailTone.Danger),
                    logoUrl,
                    preheader: $"Invoice {invoice.InvoiceNumber} requires payment review."
                )
            ),
            _ => (
                $"New commission invoice {invoice.InvoiceNumber} - {FormatAmount(invoice)}",
                Page(
                    "New commission invoice",
                    invoice.InvoiceNumber,
                    P($"Hi {Strong(adminName)},")
                        + P(
                            $"A platform commission invoice of {Em(FormatAmount(invoice))} has been generated."
                        )
                        + Callout(
                            "SCRIPE will use your saved subscription payment provider. Browser redirects are never treated as payment proof.",
                            EmailTone.Info
                        )
                        + Button(billingUrl, "View invoice"),
                    logoUrl,
                    preheader: $"Commission invoice {invoice.InvoiceNumber}: {FormatAmount(invoice)}."
                )
            ),
        };

    private static string FormatAmount(CommissionInvoice invoice) =>
        $"{invoice.TotalCommission:F3} {invoice.Currency}";
}
