using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

using MediatR;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// Handles UserSubscriptionActivatedByPaymentEvent: sends a branded payment
/// confirmation email with a PDF receipt to the end user who subscribed.
///
/// This handler fires when a Tier 2 UserSubscription transitions
/// PendingPayment → Active via a successful Stripe Connect payment.
///
/// Flow:
///   1. Resolve user email + name via IUserInfoResolver (cross-module Core abstraction)
///   2. Resolve tenant info + plan details for the email body
///   3. Generate a branded PDF receipt using QuestPDF
///   4. Send the email with the PDF attached
///
/// This is a side-effect handler — failures are logged but NEVER crash the payment flow.
/// </summary>
public sealed class UserSubscriptionPaymentEmailHandler
    : IDomainEventHandler<UserSubscriptionActivatedByPaymentEvent>
{
    // ── Brand palette (consistent with existing invoice PDF) ──
    private const string BrandPrimary = "#6366F1";
    private const string BrandDark = "#312E81";
    private const string BrandAccent = "#8B5CF6";
    private const string TextPrimary = "#111827";
    private const string TextSecondary = "#6B7280";
    private const string TextMuted = "#9CA3AF";
    private const string BorderColor = "#E5E7EB";
    private const string BgLight = "#F9FAFB";
    private const string SuccessGreen = "#059669";

    private readonly IUserInfoResolver _userInfoResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantPlanRepository _planRepo;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<UserSubscriptionPaymentEmailHandler> _logger;

    static UserSubscriptionPaymentEmailHandler()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public UserSubscriptionPaymentEmailHandler(
        IUserInfoResolver userInfoResolver,
        ITenantInfoResolver tenantInfoResolver,
        ITenantPlanRepository planRepo,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        ILogger<UserSubscriptionPaymentEmailHandler> logger)
    {
        _userInfoResolver = userInfoResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _planRepo = planRepo;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<UserSubscriptionActivatedByPaymentEvent> notification,
        CancellationToken ct)
    {
        var @event = notification.Event;

        try
        {
            _logger.LogInformation(
                "Processing UserSubscriptionActivatedByPaymentEvent for Sub {SubId} (User: {UserId}, Tenant: {TenantId})",
                @event.UserSubscriptionId, @event.UserId, @event.TenantId);

            // ── 1. Resolve user info (email + name) ──
            var userInfo = await _userInfoResolver.GetByIdAsync(@event.UserId, ct);
            if (userInfo == null || string.IsNullOrWhiteSpace(userInfo.Email))
            {
                _logger.LogWarning(
                    "No user info/email found for User {UserId}, skipping subscription email",
                    @event.UserId);
                return;
            }

            // ── 2. Resolve tenant info ──
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(@event.TenantId, ct);
            var tenantName = tenantInfo?.Name ?? "Your Organization";
            var tenantCode = tenantInfo?.Code ?? "";

            // ── 3. Resolve plan info ──
            var plan = await _planRepo.GetByIdAsync(@event.TenantPlanId, ct);
            var planName = plan?.DisplayNameEn ?? plan?.Name ?? "Subscription Plan";

            // ── 4. Build metadata ──
            var billingCycleDisplay = @event.BillingCycle switch
            {
                "Monthly" => "Monthly",
                "Yearly" => "Annual",
                "Lifetime" => "One-Time (Lifetime)",
                _ => @event.BillingCycle
            };

            var receiptNumber = $"RCT-{DateTime.UtcNow:yyyyMMdd}-{@event.UserSubscriptionId.ToString()[..8].ToUpperInvariant()}";
            var currency = @event.Currency.ToUpperInvariant();
            var amountFormatted = $"{@event.AmountPaid:N2}";
            var paymentDate = DateTime.UtcNow;

            // Next renewal date
            string? nextRenewalDate = @event.BillingCycle switch
            {
                "Monthly" => paymentDate.AddMonths(1).ToString("MMM dd, yyyy"),
                "Yearly" => paymentDate.AddYears(1).ToString("MMM dd, yyyy"),
                "Lifetime" => null, // Lifetime = no renewal
                _ => paymentDate.AddMonths(1).ToString("MMM dd, yyyy"),
            };

            // Build login URL for the user
            var loginUrl = tenantInfo != null
                ? await _urlResolver.GetLoginUrlAsync(@event.TenantId, tenantCode, ct)
                : _urlResolver.GetPlatformUrl("login");

            // ── 5. Generate PDF receipt ──
            byte[]? pdfBytes = null;
            try
            {
                pdfBytes = GeneratePdfReceipt(
                    receiptNumber, paymentDate, userInfo.Name, userInfo.Email,
                    tenantName, planName, billingCycleDisplay,
                    @event.AmountPaid, currency, nextRenewalDate,
                    @event.PaymentIntentId);
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(pdfEx,
                    "PDF receipt generation failed for UserSubscription {SubId}, sending email without attachment",
                    @event.UserSubscriptionId);
            }

            // ── 6. Build and send email ──
            var subject = $"🎉 Subscription Confirmed — Welcome to {planName}!";
            var body = BuildConfirmationEmail(
                userInfo.Name, tenantName, planName, billingCycleDisplay,
                amountFormatted, currency, nextRenewalDate, receiptNumber,
                loginUrl, paymentDate);

            var attachments = pdfBytes != null
                ? new[]
                {
                    new EmailAttachment(
                        $"NEXORA-Receipt-{receiptNumber}.pdf",
                        pdfBytes,
                        "application/pdf")
                }
                : Array.Empty<EmailAttachment>();

            await _emailSender.SendEmailAsync(
                to: userInfo.Email,
                subject: subject,
                body: body,
                cc: null,
                bcc: null,
                attachments: attachments,
                cancellationToken: ct);

            _logger.LogInformation(
                "Subscription confirmation email sent to {Email} for plan {PlanName} (Receipt: {ReceiptNumber}, Tenant: {TenantName})",
                userInfo.Email, planName, receiptNumber, tenantName);
        }
        catch (Exception ex)
        {
            // Side-effect: log and continue — NEVER fail the payment flow
            _logger.LogError(ex,
                "Failed to send subscription confirmation email for UserSubscription {SubId} (User: {UserId})",
                @event.UserSubscriptionId, @event.UserId);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  CONFIRMATION EMAIL — Enterprise-grade branded HTML
    // ════════════════════════════════════════════════════════════════════════════

    private static string BuildConfirmationEmail(
        string userName, string tenantName, string planName, string billingCycle,
        string amount, string currency, string? nextRenewalDate, string receiptNumber,
        string loginUrl, DateTime paymentDate)
    {
        var renewalRow = nextRenewalDate != null
            ? $$"""
                <tr>
                  <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Next Renewal</td>
                  <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{nextRenewalDate}}</td>
                </tr>
              """
            : "";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header Banner -->
                <div style="background: linear-gradient(135deg, #6366f1 0%, #8b5cf6 35%, #a855f7 70%, #c084fc 100%); border-radius: 16px 16px 0 0; padding: 48px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); backdrop-filter: blur(8px); border-radius: 50%; width: 72px; height: 72px; line-height: 72px; margin: 0 0 20px; font-size: 32px;">
                    🎉
                  </div>
                  <h1 style="color: #ffffff; font-size: 26px; font-weight: 700; margin: 0 0 8px; letter-spacing: -0.5px;">Subscription Confirmed!</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 15px; margin: 0; font-weight: 400;">Your {{planName}} plan is now active</p>
                </div>

                <!-- Main Body -->
                <div style="background: #ffffff; padding: 40px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 16px; line-height: 1.7; margin: 0 0 28px;">
                    Hi <strong>{{userName}}</strong>,<br/><br/>
                    Thank you for subscribing! Your payment has been successfully processed and your
                    <strong style="color: #7c3aed;">{{planName}}</strong> plan with
                    <strong>{{tenantName}}</strong> is now fully active.
                  </p>

                  <!-- Subscription Details Card -->
                  <div style="background: linear-gradient(135deg, #faf5ff 0%, #f5f3ff 100%); border: 1px solid #e9d5ff; border-radius: 12px; padding: 24px; margin: 0 0 28px;">
                    <h3 style="color: #6d28d9; font-size: 13px; font-weight: 600; text-transform: uppercase; letter-spacing: 1px; margin: 0 0 16px;">Subscription Details</h3>
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #e9d5ff;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 10px 0; border-bottom: 1px solid #e9d5ff;">{{planName}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Billing Cycle</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{billingCycle}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Organization</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{tenantName}}</td>
                      </tr>
                      {{renewalRow}}
                    </table>
                  </div>

                  <!-- Payment Summary -->
                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 12px; padding: 20px 24px; margin: 0 0 28px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #166534; font-size: 14px; font-weight: 500;">Receipt {{receiptNumber}}</td>
                        <td style="color: #166534; font-size: 22px; font-weight: 700; text-align: right;">{{currency}} {{amount}}</td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 0 0;">
                          <span style="background: #dcfce7; color: #166534; padding: 4px 12px; border-radius: 20px; font-size: 11px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.5px;">✓ Paid</span>
                        </td>
                        <td style="color: #6b7280; font-size: 12px; text-align: right; padding: 8px 0 0;">{{paymentDate:MMM dd, yyyy}}</td>
                      </tr>
                    </table>
                  </div>

                  <!-- CTA Button -->
                  <div style="text-align: center; margin: 0 0 28px;">
                    <a href="{{loginUrl}}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #8b5cf6); color: #ffffff; text-decoration: none; padding: 16px 40px; border-radius: 10px; font-size: 15px; font-weight: 600; letter-spacing: 0.3px; box-shadow: 0 4px 14px rgba(99, 102, 241, 0.4);">
                      Go to Your Dashboard →
                    </a>
                  </div>

                  <!-- What's Next Steps -->
                  <div style="background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 24px; margin: 0 0 16px;">
                    <h3 style="color: #334155; font-size: 14px; font-weight: 600; margin: 0 0 16px;">🚀 What's Next?</h3>
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top; width: 32px;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">1</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Sign in</strong> — Click the button above to access your dashboard
                        </td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">2</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Explore features</strong> — Discover all the tools included in your plan
                        </td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">3</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Get support</strong> — Contact your organization if you need any assistance
                        </td>
                      </tr>
                    </table>
                  </div>

                  <!-- PDF Notice -->
                  <div style="background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; padding: 14px 18px; text-align: center;">
                    <p style="color: #1e40af; font-size: 13px; margin: 0;">
                      📎 Your payment receipt (PDF) is attached to this email for your records.
                    </p>
                  </div>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 24px 32px; text-align: center;">
                  <p style="color: #6b7280; font-size: 12px; margin: 0 0 8px; line-height: 1.6;">
                    Need help? Contact your organization's support team.
                  </p>
                  <p style="color: #9ca3af; font-size: 11px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved. This is an automated payment confirmation.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  PDF RECEIPT GENERATOR — QuestPDF branded receipt
    // ════════════════════════════════════════════════════════════════════════════

    private static byte[] GeneratePdfReceipt(
        string receiptNumber, DateTime paymentDate,
        string userName, string userEmail,
        string tenantName, string planName, string billingCycle,
        decimal amount, string currency, string? nextRenewalDate,
        string paymentIntentId)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(TextPrimary));

                // ── Header ──
                page.Header().Background(BrandDark).Padding(30).Row(row =>
                {
                    row.RelativeItem().Column(column =>
                    {
                        column.Item().Text("NEXORA").FontSize(24).Bold().FontColor(Colors.White);
                        column.Item().PaddingTop(2).Text("Payment Receipt").FontSize(10).FontColor(BrandAccent);
                        column.Item().PaddingTop(16).Text($"Receipt #{receiptNumber}")
                            .FontSize(16).SemiBold().FontColor(Colors.White);
                    });

                    row.ConstantItem(140).AlignRight().AlignTop().Column(column =>
                    {
                        // Status badge
                        column.Item()
                            .Background("#D1FAE5")
                            .Padding(6)
                            .PaddingHorizontal(14)
                            .AlignCenter()
                            .Text("PAID")
                            .FontSize(11).Bold().FontColor("#065F46");

                        column.Item().PaddingTop(12).AlignRight().Text(text =>
                        {
                            text.Span("Date: ").FontColor(TextMuted).FontSize(9);
                            text.Span($"{paymentDate:MMM dd, yyyy}").FontColor(Colors.White).FontSize(9);
                        });
                    });
                });

                // ── Content ──
                page.Content().Padding(30).Column(column =>
                {
                    column.Spacing(8);

                    // Customer & Subscription info side-by-side
                    column.Item().Row(row =>
                    {
                        // Customer info
                        row.RelativeItem().Background(BgLight).Border(1).BorderColor(BorderColor).Padding(16).Column(col =>
                        {
                            col.Item().Text("BILLED TO").FontSize(8).Bold().FontColor(BrandPrimary).LetterSpacing(1);
                            col.Item().PaddingTop(6).Text(userName).FontSize(12).SemiBold();
                            col.Item().PaddingTop(2).Text(userEmail).FontSize(9).FontColor(TextSecondary);
                            col.Item().PaddingTop(6).Text(tenantName).FontSize(10).FontColor(TextSecondary);
                        });

                        row.ConstantItem(20); // spacer

                        // Payment details
                        row.RelativeItem().Background(BgLight).Border(1).BorderColor(BorderColor).Padding(16).Column(col =>
                        {
                            col.Item().Text("PAYMENT DETAILS").FontSize(8).Bold().FontColor(BrandPrimary).LetterSpacing(1);
                            col.Item().PaddingTop(6).Row(r =>
                            {
                                r.RelativeItem().Text("Receipt #").FontSize(9).FontColor(TextSecondary);
                                r.RelativeItem().AlignRight().Text(receiptNumber).FontSize(9).SemiBold();
                            });
                            col.Item().PaddingTop(3).Row(r =>
                            {
                                r.RelativeItem().Text("Payment Date").FontSize(9).FontColor(TextSecondary);
                                r.RelativeItem().AlignRight().Text($"{paymentDate:MMM dd, yyyy}").FontSize(9).SemiBold();
                            });
                            col.Item().PaddingTop(3).Row(r =>
                            {
                                r.RelativeItem().Text("Payment Method").FontSize(9).FontColor(TextSecondary);
                                r.RelativeItem().AlignRight().Text("Stripe").FontSize(9).SemiBold();
                            });
                        });
                    });

                    column.Item().PaddingTop(12);

                    // ── Line Items Table ──
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(35);   // #
                            columns.RelativeColumn(4);     // Description
                            columns.RelativeColumn();      // Cycle
                            columns.RelativeColumn(1.2f);  // Amount
                        });

                        // Table Header
                        table.Header(header =>
                        {
                            header.Cell().Background(BrandDark).Padding(8).Text("#").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(BrandDark).Padding(8).Text("Description").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(BrandDark).Padding(8).AlignRight().Text("Billing Cycle").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(BrandDark).Padding(8).AlignRight().Text("Amount").FontSize(9).Bold().FontColor(Colors.White);
                        });

                        // Single row
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).Text("1").FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).Text($"{planName} Subscription").FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).AlignRight().Text(billingCycle).FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).AlignRight()
                            .Text($"{currency} {amount:N2}").FontSize(9).SemiBold();
                    });

                    column.Item().PaddingTop(10);

                    // ── Total ──
                    column.Item().AlignRight().Width(240).Column(totalsCol =>
                    {
                        totalsCol.Item().PaddingVertical(4).LineHorizontal(1).LineColor(BorderColor);

                        totalsCol.Item().Background(BrandDark).Padding(10).Row(r =>
                        {
                            r.RelativeItem().Text($"TOTAL ({currency})").FontSize(11).Bold().FontColor(Colors.White);
                            r.ConstantItem(100).AlignRight().Text($"{amount:N2}").FontSize(14).Bold().FontColor(Colors.White);
                        });
                    });

                    // ── Next Renewal ──
                    if (nextRenewalDate != null)
                    {
                        column.Item().PaddingTop(16).Background("#FFFBEB").Border(1).BorderColor("#FDE68A")
                            .Padding(14).Row(r =>
                        {
                            r.ConstantItem(24).AlignMiddle().Text("📅").FontSize(14);
                            r.RelativeItem().AlignMiddle().PaddingLeft(8).Column(c =>
                            {
                                c.Item().Text("Next Renewal").FontSize(11).SemiBold().FontColor("#92400E");
                                c.Item().PaddingTop(2).Text($"Your subscription will automatically renew on {nextRenewalDate}.")
                                    .FontSize(9).FontColor("#78350F");
                            });
                        });
                    }

                    // ── Payment Confirmation Banner ──
                    column.Item().PaddingTop(16).Background("#F0FDF4").Border(1).BorderColor("#BBF7D0")
                        .Padding(14).Row(r =>
                    {
                        r.ConstantItem(24).AlignMiddle().Text("✓").FontSize(16).FontColor(SuccessGreen);
                        r.RelativeItem().AlignMiddle().PaddingLeft(8).Column(c =>
                        {
                            c.Item().Text("Payment Successful").FontSize(11).SemiBold().FontColor("#065F46");
                            c.Item().PaddingTop(2).Text($"Payment processed on {paymentDate:MMM dd, yyyy}. Thank you for subscribing.")
                                .FontSize(9).FontColor("#166534");
                        });
                    });

                    // ── Transaction Reference ──
                    column.Item().PaddingTop(12).Text(text =>
                    {
                        text.Span("Transaction Reference: ").FontSize(8).FontColor(TextMuted);
                        text.Span(paymentIntentId).FontSize(8).FontColor(TextSecondary);
                    });
                });

                // ── Footer ──
                page.Footer().BorderTop(1).BorderColor(BorderColor).Padding(16).PaddingHorizontal(30).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("NEXORA Payment Receipt").FontSize(8).SemiBold().FontColor(BrandPrimary);
                        col.Item().PaddingTop(2).Text("This is a system-generated receipt. No signature required.")
                            .FontSize(7).FontColor(TextMuted);
                    });
                    row.ConstantItem(100).AlignRight().AlignBottom().Text(text =>
                    {
                        text.Span("Page ").FontSize(8).FontColor(TextMuted);
                        text.CurrentPageNumber().FontSize(8).FontColor(TextSecondary);
                        text.Span(" / ").FontSize(8).FontColor(TextMuted);
                        text.TotalPages().FontSize(8).FontColor(TextSecondary);
                    });
                });
            });
        }).GeneratePdf();
    }
}
