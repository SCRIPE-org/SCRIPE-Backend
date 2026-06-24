// FILE-EXCEPTION: file length

using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// Handles UserSubscriptionActivatedByPaymentEvent: sends a TENANT-BRANDED payment
/// confirmation email with a PDF receipt to the end user who subscribed.
///
/// IMPORTANT: This email is sent FROM the tenant TO their end user.
/// The end user does NOT know what SCRIPE is — they only know the tenant's brand.
/// All branding (colors, logo, company name) comes from tenant settings.
/// Links point to the tenant's CLIENT-FACING application, NOT the admin portal.
///
/// This is a side-effect handler — failures are logged but NEVER crash the payment flow.
/// </summary>
public sealed class UserSubscriptionPaymentEmailHandler
    : IDomainEventHandler<UserSubscriptionActivatedByPaymentEvent>
{
    // ── Fallback palette (used when tenant has no custom colors) ──
    private const string DefaultPrimary = "#6366F1";
    private const string DefaultSecondary = "#8B5CF6";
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
                "Processing subscription email for Sub {SubId} (User: {UserId}, Tenant: {TenantId})",
                @event.UserSubscriptionId, @event.UserId, @event.TenantId);

            // ── 1. Resolve user info ──
            var userInfo = await _userInfoResolver.GetByIdAsync(@event.UserId, ct);
            if (userInfo == null || string.IsNullOrWhiteSpace(userInfo.Email))
            {
                _logger.LogWarning("No email for User {UserId}, skipping", @event.UserId);
                return;
            }

            // ── 2. Resolve tenant branding ──
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(@event.TenantId, ct);
            var brandName = tenantInfo?.CompanyName ?? tenantInfo?.Name ?? "Your Organization";
            var tenantCode = tenantInfo?.Code ?? "";
            var primaryColor = tenantInfo?.PrimaryColor ?? DefaultPrimary;
            var secondaryColor = tenantInfo?.SecondaryColor ?? DefaultSecondary;
            var logoUrl = tenantInfo?.LogoUrl;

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

            string? nextRenewalDate = @event.BillingCycle switch
            {
                "Monthly" => paymentDate.AddMonths(1).ToString("MMM dd, yyyy"),
                "Yearly" => paymentDate.AddYears(1).ToString("MMM dd, yyyy"),
                "Lifetime" => null,
                _ => paymentDate.AddMonths(1).ToString("MMM dd, yyyy"),
            };

            // Build the TENANT's client-facing app URL (NOT the admin portal)
            var dashboardUrl = tenantInfo != null
                ? await _urlResolver.GetTenantUrlAsync(@event.TenantId, tenantCode, "dashboard", ct)
                : _urlResolver.GetPlatformUrl("dashboard");

            // ── 5. Generate PDF receipt ──
            byte[]? pdfBytes = null;
            try
            {
                pdfBytes = GeneratePdfReceipt(
                    receiptNumber, paymentDate, userInfo.Name, userInfo.Email,
                    brandName, logoUrl, primaryColor, planName, billingCycleDisplay,
                    @event.AmountPaid, currency, nextRenewalDate, @event.PaymentIntentId);
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(pdfEx, "PDF generation failed for Sub {SubId}", @event.UserSubscriptionId);
            }

            // ── 6. Build and send email ──
            var subject = $"Subscription Confirmed — Welcome to {planName}!";
            var body = BuildConfirmationEmail(
                userInfo.Name, brandName, logoUrl, primaryColor, secondaryColor,
                planName, billingCycleDisplay, amountFormatted, currency,
                nextRenewalDate, receiptNumber, dashboardUrl, paymentDate);

            var attachments = pdfBytes != null
                ? new[] { new EmailAttachment($"{brandName}-Receipt-{receiptNumber}.pdf", pdfBytes, "application/pdf") }
                : Array.Empty<EmailAttachment>();

            await _emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(
                recipient: userInfo.Email, subject: subject, body: body,
                cc: null, bcc: null, attachments: attachments, cancellationToken: ct);

            _logger.LogInformation(
                "Subscription email sent for subscription {SubscriptionId} (Receipt: {Receipt})",
                @event.UserSubscriptionId, receiptNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed subscription email for Sub {SubId}", @event.UserSubscriptionId);
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TENANT-BRANDED CONFIRMATION EMAIL
    //  - Zero SCRIPE references
    //  - Colors from tenant settings (PrimaryColor / SecondaryColor)
    //  - Logo from tenant settings (LogoUrl)
    //  - Links to tenant's client app (NOT admin portal)
    // ════════════════════════════════════════════════════════════════════════════

    private static string BuildConfirmationEmail(
        string userName, string brandName, string? logoUrl,
        string primaryColor, string secondaryColor,
        string planName, string billingCycle,
        string amount, string currency, string? nextRenewalDate,
        string receiptNumber, string dashboardUrl, DateTime paymentDate)
    {
        var darkenedPrimary = primaryColor; // Use as-is; CSS handles gradient
        var renewalRow = nextRenewalDate != null
            ? $"""
                <tr>
                  <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Next Renewal</td>
                  <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{nextRenewalDate}</td>
                </tr>
              """
            : "";

        var logoHtml = !string.IsNullOrWhiteSpace(logoUrl)
            ? $"""<img src="{logoUrl}" alt="{brandName}" style="max-height: 48px; max-width: 180px; margin: 0 0 16px;" />"""
            : $"""<div style="font-size: 28px; font-weight: 800; color: #ffffff; letter-spacing: -1px; margin: 0 0 16px;">{brandName}</div>""";

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #f1f5f9; padding: 0; margin: 0;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Tenant-Branded Header -->
                <div style="background: linear-gradient(135deg, {primaryColor} 0%, {secondaryColor} 100%); border-radius: 16px 16px 0 0; padding: 48px 32px; text-align: center;">
                  {logoHtml}
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">✓</div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px;">Subscription Confirmed!</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">Your {planName} plan is now active</p>
                </div>

                <!-- Main Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{userName}</strong>,<br/><br/>
                    Thank you for subscribing! Your payment has been processed and your
                    <strong style="color: {primaryColor};">{planName}</strong> plan with
                    <strong>{brandName}</strong> is now fully active.
                  </p>

                  <!-- Subscription Details -->
                  <div style="background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 24px; margin: 0 0 24px;">
                    <h3 style="color: {primaryColor}; font-size: 12px; font-weight: 600; text-transform: uppercase; letter-spacing: 1px; margin: 0 0 14px;">Subscription Details</h3>
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #e2e8f0;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 10px 0; border-bottom: 1px solid #e2e8f0;">{planName}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Billing Cycle</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{billingCycle}</td>
                      </tr>
                      {renewalRow}
                    </table>
                  </div>

                  <!-- Payment Summary -->
                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 12px; padding: 20px 24px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #166534; font-size: 13px; font-weight: 500;">Receipt {receiptNumber}</td>
                        <td style="color: #166534; font-size: 22px; font-weight: 700; text-align: right;">{currency} {amount}</td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 0 0;">
                          <span style="background: #dcfce7; color: #166534; padding: 4px 12px; border-radius: 20px; font-size: 11px; font-weight: 600; text-transform: uppercase;">✓ Paid</span>
                        </td>
                        <td style="color: #6b7280; font-size: 12px; text-align: right; padding: 8px 0 0;">{paymentDate:MMM dd, yyyy}</td>
                      </tr>
                    </table>
                  </div>

                  <!-- CTA — Links to tenant's CLIENT app -->
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{dashboardUrl}" style="display: inline-block; background: linear-gradient(135deg, {primaryColor}, {secondaryColor}); color: #ffffff; text-decoration: none; padding: 14px 36px; border-radius: 10px; font-size: 15px; font-weight: 600;">
                      Go to My Account →
                    </a>
                  </div>

                  <!-- PDF Notice -->
                  <div style="background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; padding: 12px 16px; text-align: center;">
                    <p style="color: #1e40af; font-size: 12px; margin: 0;">📎 Your payment receipt is attached to this email.</p>
                  </div>
                </div>

                <!-- Tenant-Branded Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #6b7280; font-size: 12px; margin: 0 0 6px;">
                    Questions? Contact <strong>{brandName}</strong> support.
                  </p>
                  <p style="color: #9ca3af; font-size: 11px; margin: 0;">
                    © {DateTime.UtcNow.Year} {brandName}. All rights reserved.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TENANT-BRANDED PDF RECEIPT
    //  - Tenant name as the merchant (NOT SCRIPE)
    //  - Tenant logo if available
    //  - Tenant primary color for header/accents
    // ════════════════════════════════════════════════════════════════════════════

    private static byte[] GeneratePdfReceipt(
        string receiptNumber, DateTime paymentDate,
        string userName, string userEmail,
        string brandName, string? logoUrl, string primaryColor,
        string planName, string billingCycle,
        decimal amount, string currency, string? nextRenewalDate,
        string paymentIntentId)
    {
        // Derive a darker shade for headers (simple approach: use primary as-is)
        var headerBg = primaryColor;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(TextPrimary));

                // ── Header — Tenant branded ──
                page.Header().Background(headerBg).Padding(30).Row(row =>
                {
                    row.RelativeItem().Column(column =>
                    {
                        // Tenant brand name (not SCRIPE)
                        column.Item().Text(brandName).FontSize(22).Bold().FontColor(Colors.White);
                        column.Item().PaddingTop(2).Text("Payment Receipt").FontSize(10).FontColor("#B3FFFFFF");
                        column.Item().PaddingTop(14).Text($"Receipt #{receiptNumber}")
                            .FontSize(15).SemiBold().FontColor(Colors.White);
                    });

                    row.ConstantItem(130).AlignRight().AlignTop().Column(column =>
                    {
                        column.Item()
                            .Background("#D1FAE5").Padding(6).PaddingHorizontal(14)
                            .AlignCenter().Text("PAID").FontSize(11).Bold().FontColor("#065F46");
                        column.Item().PaddingTop(10).AlignRight().Text(text =>
                        {
                            text.Span("Date: ").FontColor("#99FFFFFF").FontSize(9);
                            text.Span($"{paymentDate:MMM dd, yyyy}").FontColor(Colors.White).FontSize(9);
                        });
                    });
                });

                // ── Content ──
                page.Content().Padding(30).Column(column =>
                {
                    column.Spacing(8);

                    // Billed To & Payment Details
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Background(BgLight).Border(1).BorderColor(BorderColor).Padding(16).Column(col =>
                        {
                            col.Item().Text("BILLED TO").FontSize(8).Bold().FontColor(headerBg).LetterSpacing(1);
                            col.Item().PaddingTop(6).Text(userName).FontSize(12).SemiBold();
                            col.Item().PaddingTop(2).Text(userEmail).FontSize(9).FontColor(TextSecondary);
                        });

                        row.ConstantItem(20);

                        row.RelativeItem().Background(BgLight).Border(1).BorderColor(BorderColor).Padding(16).Column(col =>
                        {
                            col.Item().Text("FROM").FontSize(8).Bold().FontColor(headerBg).LetterSpacing(1);
                            col.Item().PaddingTop(6).Text(brandName).FontSize(12).SemiBold();
                            col.Item().PaddingTop(3).Row(r =>
                            {
                                r.RelativeItem().Text("Payment Method").FontSize(9).FontColor(TextSecondary);
                                r.RelativeItem().AlignRight().Text("Online Payment").FontSize(9).SemiBold();
                            });
                        });
                    });

                    column.Item().PaddingTop(12);

                    // Line Items Table
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(35);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn();
                            columns.RelativeColumn(1.2f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(headerBg).Padding(8).Text("#").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(headerBg).Padding(8).Text("Description").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(headerBg).Padding(8).AlignRight().Text("Billing Cycle").FontSize(9).Bold().FontColor(Colors.White);
                            header.Cell().Background(headerBg).Padding(8).AlignRight().Text("Amount").FontSize(9).Bold().FontColor(Colors.White);
                        });

                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).Text("1").FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).Text($"{planName} Subscription").FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).AlignRight().Text(billingCycle).FontSize(9);
                        table.Cell().BorderBottom(1).BorderColor(BorderColor).Padding(8).AlignRight()
                            .Text($"{currency} {amount:N2}").FontSize(9).SemiBold();
                    });

                    column.Item().PaddingTop(10);

                    // Total
                    column.Item().AlignRight().Width(240).Column(totalsCol =>
                    {
                        totalsCol.Item().PaddingVertical(4).LineHorizontal(1).LineColor(BorderColor);
                        totalsCol.Item().Background(headerBg).Padding(10).Row(r =>
                        {
                            r.RelativeItem().Text($"TOTAL ({currency})").FontSize(11).Bold().FontColor(Colors.White);
                            r.ConstantItem(100).AlignRight().Text($"{amount:N2}").FontSize(14).Bold().FontColor(Colors.White);
                        });
                    });

                    // Next Renewal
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

                    // Payment Confirmation
                    column.Item().PaddingTop(16).Background("#F0FDF4").Border(1).BorderColor("#BBF7D0")
                        .Padding(14).Row(r =>
                    {
                        r.ConstantItem(24).AlignMiddle().Text("✓").FontSize(16).FontColor(SuccessGreen);
                        r.RelativeItem().AlignMiddle().PaddingLeft(8).Column(c =>
                        {
                            c.Item().Text("Payment Successful").FontSize(11).SemiBold().FontColor("#065F46");
                            c.Item().PaddingTop(2).Text($"Processed on {paymentDate:MMM dd, yyyy}. Thank you for subscribing.")
                                .FontSize(9).FontColor("#166534");
                        });
                    });

                    column.Item().PaddingTop(12).Text(text =>
                    {
                        text.Span("Reference: ").FontSize(8).FontColor(TextMuted);
                        text.Span(paymentIntentId).FontSize(8).FontColor(TextSecondary);
                    });
                });

                // ── Footer — Tenant branded ──
                page.Footer().BorderTop(1).BorderColor(BorderColor).Padding(16).PaddingHorizontal(30).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text($"{brandName} — Payment Receipt").FontSize(8).SemiBold().FontColor(headerBg);
                        col.Item().PaddingTop(2).Text("This is a system-generated receipt. No signature required.")
                            .FontSize(7).FontColor(TextMuted);
                    });
                    row.ConstantItem(80).AlignRight().AlignBottom().Text(text =>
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
