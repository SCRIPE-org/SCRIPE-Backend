// FILE-EXCEPTION: file length

using System.Net;
using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Application.Emails;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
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
/// The email document itself is built by <see cref="TenantBrandedEmailTheme"/> — this class
/// resolves and sanitizes tenant/user/plan data, then calls the theme and sends. It never routes
/// through Core.Application.Emails.ScripeEmailTheme, which hardcodes SCRIPE's own brand name and
/// would leak it into a document the end user must believe came only from the tenant.
///
/// This is a side-effect handler — failures are logged but NEVER crash the payment flow.
/// </summary>
public sealed partial class UserSubscriptionPaymentEmailHandler
    : IDomainEventHandler<UserSubscriptionActivatedByPaymentEvent>
{
    // ── Fallback palette (SCRIPE-supplied; used when the tenant has no usable colors) ──
    private const string DefaultPrimary = "#C6FF00";
    private const string DefaultSecondary = "#3F4347";

    // Ink / White — the only two candidate foregrounds. Which one sits on a given fill is decided
    // by ForegroundFor's luminance comparison, never by whether the fill happens to equal the
    // SCRIPE default: a tenant who picks their own pale/near-white brand color deserves the same
    // legible-text guarantee SCRIPE's own default gets.
    private const string Ink = "#0D0D0E";
    private const string White = "#FFFFFF";

    // Accent Text Light. A brand colour bright enough to serve as a FILL is not automatically
    // legible as TEXT on a light surface — Signal Lime measures 1.19:1 on white, which is why
    // this exists separately from DefaultPrimary rather than reusing it.
    private const string DefaultPrimaryOnLight = "#4C6200";

    // QuestPDF's own docs: "the library searches all fonts available in the runtime environment
    // ... this may fail in the cloud where fonts are usually not installed." These are common
    // Windows-shipped families with Arabic coverage; a permanent fix means bundling and
    // registering a real Arabic TTF via QuestPDF.Drawing.FontManager, which needs a new binary
    // asset file outside this handler's ownership — flagged as a residual gap, not silently
    // assumed to work everywhere this receipt might one day render.
    private static readonly string[] ArabicCapablePdfFontFamilies = ["Segoe UI", "Tahoma", "Arial"];

    private const int MaxFileNameBrandLength = 40;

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
    private readonly ICurrentUser _currentUser;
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
        ICurrentUser currentUser,
        ILogger<UserSubscriptionPaymentEmailHandler> logger
    )
    {
        _userInfoResolver = userInfoResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _planRepo = planRepo;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<UserSubscriptionActivatedByPaymentEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        try
        {
            _logger.LogInformation(
                "Processing subscription email for Sub {SubId} (User: {UserId}, Tenant: {TenantId})",
                @event.UserSubscriptionId,
                @event.UserId,
                @event.TenantId
            );

            // ── 1. Resolve user info ──
            var userInfo = await _userInfoResolver.GetByIdAsync(@event.UserId, ct);
            if (userInfo == null || string.IsNullOrWhiteSpace(userInfo.Email))
            {
                _logger.LogWarning("No email for User {UserId}, skipping", @event.UserId);
                return;
            }

            // ── 2. Resolve tenant branding ──
            // Every branding field on TenantBasicInfo is unconstrained free text, and this is the
            // one boundary where it enters an HTML document, a stylesheet, and a MIME filename.
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(@event.TenantId, ct);
            var brandName = tenantInfo?.CompanyName ?? tenantInfo?.Name ?? "Your Organization";
            var tenantCode = tenantInfo?.Code ?? "";
            var primaryColor = SafeColor(tenantInfo?.PrimaryColor, DefaultPrimary);
            var secondaryColor = SafeColor(tenantInfo?.SecondaryColor, DefaultSecondary);
            var primaryForeground = ForegroundFor(primaryColor);
            var logoUrl = SafeLogoUrl(tenantInfo?.LogoUrl);

            // Neither UserBasicInfo nor TenantBasicInfo carries a locale/language field, and the
            // triggering event carries none either — there is no stored per-user or per-tenant
            // locale preference this handler can reach. ICurrentUser.Language is the only locale
            // signal available anywhere in this codebase; it reflects the acting request
            // principal, which equals the paying end user only when this event happens to fire
            // inside their own authenticated request. The common path here is a Stripe/Stripe
            // Connect webhook, which is unauthenticated, so this resolves to its "en" fallback in
            // that case. This is a best-effort signal, not a real user-locale-preference lookup.
            var rtl = string.Equals(
                _currentUser.Language,
                "ar",
                StringComparison.OrdinalIgnoreCase
            );

            // ── 3. Resolve plan info ──
            var plan = await _planRepo.GetByIdAsync(@event.TenantPlanId, ct);
            var planName = plan?.DisplayNameEn ?? plan?.Name ?? "Subscription Plan";

            // ── 4. Build metadata ──
            var billingCycleDisplay = @event.BillingCycle switch
            {
                "Monthly" => "Monthly",
                "Yearly" => "Annual",
                "Lifetime" => "One-Time (Lifetime)",
                _ => @event.BillingCycle,
            };

            var receiptNumber =
                $"RCT-{DateTime.UtcNow:yyyyMMdd}-{@event.UserSubscriptionId.ToString()[..8].ToUpperInvariant()}";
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
            var dashboardUrl =
                tenantInfo != null
                    ? await _urlResolver.GetTenantUrlAsync(
                        @event.TenantId,
                        tenantCode,
                        "dashboard",
                        ct
                    )
                    : _urlResolver.GetPlatformUrl("dashboard");

            // ── 5. Generate PDF receipt ──
            byte[]? pdfBytes = null;
            try
            {
                pdfBytes = GeneratePdfReceipt(
                    receiptNumber,
                    paymentDate,
                    userInfo.Name,
                    userInfo.Email,
                    brandName,
                    logoUrl,
                    primaryColor,
                    primaryForeground,
                    planName,
                    billingCycleDisplay,
                    @event.AmountPaid,
                    currency,
                    nextRenewalDate,
                    @event.PaymentIntentId,
                    rtl
                );
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(
                    pdfEx,
                    "PDF generation failed for Sub {SubId}",
                    @event.UserSubscriptionId
                );
            }

            // ── 6. Build and send email ──
            // MailMessage.Subject rejects CR/LF outright, so an unfolded plan name would throw
            // into the outer catch and silently cost the user their confirmation entirely.
            var subject = $"Subscription Confirmed — Welcome to {SingleLine(planName)}!";
            var brand = new TenantBrandPalette(
                primaryColor,
                secondaryColor,
                primaryForeground,
                logoUrl,
                Html(brandName)
            );
            var body = BuildConfirmationEmail(
                userInfo.Name,
                brand,
                planName,
                billingCycleDisplay,
                amountFormatted,
                currency,
                nextRenewalDate,
                receiptNumber,
                dashboardUrl,
                paymentDate,
                rtl
            );

            // A brand written entirely in a non-Latin script sanitizes to nothing, so the brand
            // segment is dropped rather than emitting a leading separator.
            var fileNameBrand = SafeFileNameBrand(brandName);
            var attachmentName =
                fileNameBrand.Length > 0
                    ? $"{fileNameBrand}-Receipt-{receiptNumber}.pdf"
                    : $"Receipt-{receiptNumber}.pdf";

            var attachments =
                pdfBytes != null
                    ? new[] { new EmailAttachment(attachmentName, pdfBytes, "application/pdf") }
                    : Array.Empty<EmailAttachment>();

            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(
                    recipient: userInfo.Email,
                    subject: subject,
                    body: body,
                    cc: null,
                    bcc: null,
                    attachments: attachments,
                    cancellationToken: ct
                );

            _logger.LogInformation(
                "Subscription email sent for subscription {SubscriptionId} (Receipt: {Receipt})",
                @event.UserSubscriptionId,
                receiptNumber
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed subscription email for Sub {SubId}",
                @event.UserSubscriptionId
            );
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TENANT-BRANDED CONFIRMATION EMAIL
    //  - Zero SCRIPE references
    //  - Colors from tenant settings (PrimaryColor / SecondaryColor)
    //  - Logo from tenant settings (LogoUrl)
    //  - Links to tenant's client app (NOT admin portal)
    // ════════════════════════════════════════════════════════════════════════════

    /// <remarks>
    /// <paramref name="brand"/> must already carry a sanitized palette (<see cref="SafeColor"/> /
    /// <see cref="ForegroundFor"/> / <see cref="SafeLogoUrl"/>) and an HTML-encoded brand name —
    /// building it from raw tenant data is the caller's job, not this method's, because
    /// <see cref="GeneratePdfReceipt"/> needs the same underlying values un-encoded. Every other
    /// text value is HTML-encoded here before it reaches <see cref="TenantBrandedEmailTheme"/>,
    /// which performs no sanitization of its own.
    /// </remarks>
    private static string BuildConfirmationEmail(
        string userName,
        TenantBrandPalette brand,
        string planName,
        string billingCycle,
        string amount,
        string currency,
        string? nextRenewalDate,
        string receiptNumber,
        string dashboardUrl,
        DateTime paymentDate,
        bool rtl
    )
    {
        // The card interior is a light surface, so the brand colour cannot be used as text there.
        var primaryOnLight = TextOnLight(brand.PrimaryColor);

        var safeUserName = Html(userName);
        var safePlanName = Html(planName);
        var safeBillingCycle = Html(billingCycle);
        var safeCurrency = Html(currency);
        var safeAmount = Html(amount);
        var safeReceiptNumber = Html(receiptNumber);
        var safeDashboardUrl = Html(dashboardUrl);

        var detailRows = new List<string>
        {
            TenantBrandedEmailTheme.Row("Plan", safePlanName, rtl, isLast: false),
            TenantBrandedEmailTheme.Row(
                "Billing Cycle",
                safeBillingCycle,
                rtl,
                isLast: nextRenewalDate == null
            ),
        };
        if (nextRenewalDate != null)
            detailRows.Add(
                TenantBrandedEmailTheme.Row(
                    "Next Renewal",
                    Html(nextRenewalDate),
                    rtl,
                    isLast: true
                )
            );

        var detailsCard = TenantBrandedEmailTheme.Card(
            TenantBrandedEmailTheme.Rows([.. detailRows]),
            heading: "Subscription Details",
            headingColor: primaryOnLight,
            rtl: rtl
        );

        var paymentSummary = TenantBrandedEmailTheme.PaymentSummary(
            $"Receipt {safeReceiptNumber}",
            $"{safeCurrency} {safeAmount}",
            "✓ Paid",
            paymentDate.ToString("MMM dd, yyyy"),
            rtl
        );

        var cta = TenantBrandedEmailTheme.Button(
            safeDashboardUrl,
            "Go to My Account →",
            brand,
            rtl
        );

        var notice = TenantBrandedEmailTheme.Notice(
            "📎 Your payment receipt is attached to this email.",
            rtl
        );

        var intro = TenantBrandedEmailTheme.P(
            $"""
            Hi {TenantBrandedEmailTheme.Strong(safeUserName)},<br/><br/>
            Thank you for subscribing! Your payment has been processed and your
            {TenantBrandedEmailTheme.Em(safePlanName, primaryOnLight)} plan with
            {TenantBrandedEmailTheme.Strong(brand.BrandName)} is now fully active.
            """,
            rtl
        );

        var contentHtml = string.Concat(intro, detailsCard, paymentSummary, cta, notice);

        return TenantBrandedEmailTheme.Page(
            brand,
            title: "Subscription Confirmed!",
            tagline: $"Your {safePlanName} plan is now active",
            contentHtml: contentHtml,
            rtl: rtl,
            footerNote: $"Questions? Contact {TenantBrandedEmailTheme.Strong(brand.BrandName)} support."
        );
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TENANT-BRANDED PDF RECEIPT
    //  - Tenant name as the merchant (NOT SCRIPE)
    //  - Tenant logo if available
    //  - Tenant primary color for header/accents
    // ════════════════════════════════════════════════════════════════════════════

    private static byte[] GeneratePdfReceipt(
        string receiptNumber,
        DateTime paymentDate,
        string userName,
        string userEmail,
        string brandName,
        string? logoUrl,
        string primaryColor,
        string primaryForeground,
        string planName,
        string billingCycle,
        decimal amount,
        string currency,
        string? nextRenewalDate,
        string paymentIntentId,
        bool rtl
    )
    {
        // Derive a darker shade for headers (simple approach: use primary as-is)
        var headerBg = primaryColor;

        // Column labels and the footer brand line sit on the page's light background, not on
        // headerBg — a receipt is printed, so these must stay legible independent of the fill.
        var headerOnLight = TextOnLight(primaryColor);

        // QuestPDF hex is #AARRGGBB, so the alpha prefixes the already-validated 6-digit foreground.
        var headerFgMuted = $"#B3{primaryForeground[1..]}";
        var headerFgFaint = $"#99{primaryForeground[1..]}";

        return Document
            .Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(0);
                    page.PageColor(Colors.White);

                    // ContentFromRightToLeft mirrors row order and default text alignment for the
                    // whole page, per QuestPDF's own content-direction contract. It does NOT flip the
                    // explicit .AlignRight()/.AlignLeft() calls used throughout this method for
                    // "trailing edge of the row" columns (amount, date, badge) — those stay visually
                    // on the right even in RTL unless each one is converted to a direction-aware
                    // helper, which is a larger, higher-risk rewrite left as follow-up work.
                    if (rtl)
                        page.ContentFromRightToLeft();

                    // The default font here (QuestPDF's bundled Lato) carries no Arabic glyphs. These
                    // are common Windows-shipped families with Arabic coverage — see
                    // ArabicCapablePdfFontFamilies for why this is a best-effort choice, not a
                    // guaranteed one, on non-Windows hosts.
                    page.DefaultTextStyle(x =>
                    {
                        var style = x.FontSize(10).FontColor(TextPrimary);
                        return rtl ? style.FontFamily(ArabicCapablePdfFontFamilies) : style;
                    });

                    // ── Header — Tenant branded ──
                    page.Header()
                        .Background(headerBg)
                        .Padding(30)
                        .Row(row =>
                        {
                            row.RelativeItem()
                                .Column(column =>
                                {
                                    // Tenant brand name (not SCRIPE)
                                    column
                                        .Item()
                                        .Text(brandName)
                                        .FontSize(22)
                                        .Bold()
                                        .FontColor(primaryForeground);
                                    column
                                        .Item()
                                        .PaddingTop(2)
                                        .Text("Payment Receipt")
                                        .FontSize(10)
                                        .FontColor(headerFgMuted);
                                    column
                                        .Item()
                                        .PaddingTop(14)
                                        .Text($"Receipt #{receiptNumber}")
                                        .FontSize(15)
                                        .SemiBold()
                                        .FontColor(primaryForeground);
                                });

                            row.ConstantItem(130)
                                .AlignRight()
                                .AlignTop()
                                .Column(column =>
                                {
                                    column
                                        .Item()
                                        .Background("#D1FAE5")
                                        .Padding(6)
                                        .PaddingHorizontal(14)
                                        .AlignCenter()
                                        .Text("PAID")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor("#065F46");
                                    column
                                        .Item()
                                        .PaddingTop(10)
                                        .AlignRight()
                                        .Text(text =>
                                        {
                                            text.Span("Date: ")
                                                .FontColor(headerFgFaint)
                                                .FontSize(9);
                                            text.Span($"{paymentDate:MMM dd, yyyy}")
                                                .FontColor(primaryForeground)
                                                .FontSize(9);
                                        });
                                });
                        });

                    // ── Content ──
                    page.Content()
                        .Padding(30)
                        .Column(column =>
                        {
                            column.Spacing(8);

                            // Billed To & Payment Details
                            column
                                .Item()
                                .Row(row =>
                                {
                                    row.RelativeItem()
                                        .Background(BgLight)
                                        .Border(1)
                                        .BorderColor(BorderColor)
                                        .Padding(16)
                                        .Column(col =>
                                        {
                                            col.Item()
                                                .Text("BILLED TO")
                                                .FontSize(8)
                                                .Bold()
                                                .FontColor(headerOnLight)
                                                .LetterSpacing(1);
                                            col.Item()
                                                .PaddingTop(6)
                                                .Text(userName)
                                                .FontSize(12)
                                                .SemiBold();
                                            col.Item()
                                                .PaddingTop(2)
                                                .Text(userEmail)
                                                .FontSize(9)
                                                .FontColor(TextSecondary);
                                        });

                                    row.ConstantItem(20);

                                    row.RelativeItem()
                                        .Background(BgLight)
                                        .Border(1)
                                        .BorderColor(BorderColor)
                                        .Padding(16)
                                        .Column(col =>
                                        {
                                            col.Item()
                                                .Text("FROM")
                                                .FontSize(8)
                                                .Bold()
                                                .FontColor(headerOnLight)
                                                .LetterSpacing(1);
                                            col.Item()
                                                .PaddingTop(6)
                                                .Text(brandName)
                                                .FontSize(12)
                                                .SemiBold();
                                            col.Item()
                                                .PaddingTop(3)
                                                .Row(r =>
                                                {
                                                    r.RelativeItem()
                                                        .Text("Payment Method")
                                                        .FontSize(9)
                                                        .FontColor(TextSecondary);
                                                    r.RelativeItem()
                                                        .AlignRight()
                                                        .Text("Online Payment")
                                                        .FontSize(9)
                                                        .SemiBold();
                                                });
                                        });
                                });

                            column.Item().PaddingTop(12);

                            // Line Items Table
                            column
                                .Item()
                                .Table(table =>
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
                                        header
                                            .Cell()
                                            .Background(headerBg)
                                            .Padding(8)
                                            .Text("#")
                                            .FontSize(9)
                                            .Bold()
                                            .FontColor(primaryForeground);
                                        header
                                            .Cell()
                                            .Background(headerBg)
                                            .Padding(8)
                                            .Text("Description")
                                            .FontSize(9)
                                            .Bold()
                                            .FontColor(primaryForeground);
                                        header
                                            .Cell()
                                            .Background(headerBg)
                                            .Padding(8)
                                            .AlignRight()
                                            .Text("Billing Cycle")
                                            .FontSize(9)
                                            .Bold()
                                            .FontColor(primaryForeground);
                                        header
                                            .Cell()
                                            .Background(headerBg)
                                            .Padding(8)
                                            .AlignRight()
                                            .Text("Amount")
                                            .FontSize(9)
                                            .Bold()
                                            .FontColor(primaryForeground);
                                    });

                                    table
                                        .Cell()
                                        .BorderBottom(1)
                                        .BorderColor(BorderColor)
                                        .Padding(8)
                                        .Text("1")
                                        .FontSize(9);
                                    table
                                        .Cell()
                                        .BorderBottom(1)
                                        .BorderColor(BorderColor)
                                        .Padding(8)
                                        .Text($"{planName} Subscription")
                                        .FontSize(9);
                                    table
                                        .Cell()
                                        .BorderBottom(1)
                                        .BorderColor(BorderColor)
                                        .Padding(8)
                                        .AlignRight()
                                        .Text(billingCycle)
                                        .FontSize(9);
                                    table
                                        .Cell()
                                        .BorderBottom(1)
                                        .BorderColor(BorderColor)
                                        .Padding(8)
                                        .AlignRight()
                                        .Text($"{currency} {amount:N2}")
                                        .FontSize(9)
                                        .SemiBold();
                                });

                            column.Item().PaddingTop(10);

                            // Total
                            column
                                .Item()
                                .AlignRight()
                                .Width(240)
                                .Column(totalsCol =>
                                {
                                    totalsCol
                                        .Item()
                                        .PaddingVertical(4)
                                        .LineHorizontal(1)
                                        .LineColor(BorderColor);
                                    totalsCol
                                        .Item()
                                        .Background(headerBg)
                                        .Padding(10)
                                        .Row(r =>
                                        {
                                            r.RelativeItem()
                                                .Text($"TOTAL ({currency})")
                                                .FontSize(11)
                                                .Bold()
                                                .FontColor(primaryForeground);
                                            r.ConstantItem(100)
                                                .AlignRight()
                                                .Text($"{amount:N2}")
                                                .FontSize(14)
                                                .Bold()
                                                .FontColor(primaryForeground);
                                        });
                                });

                            // Next Renewal
                            if (nextRenewalDate != null)
                            {
                                column
                                    .Item()
                                    .PaddingTop(16)
                                    .Background("#FFFBEB")
                                    .Border(1)
                                    .BorderColor("#FDE68A")
                                    .Padding(14)
                                    .Row(r =>
                                    {
                                        r.ConstantItem(24).AlignMiddle().Text("📅").FontSize(14);
                                        r.RelativeItem()
                                            .AlignMiddle()
                                            .PaddingLeft(8)
                                            .Column(c =>
                                            {
                                                c.Item()
                                                    .Text("Next Renewal")
                                                    .FontSize(11)
                                                    .SemiBold()
                                                    .FontColor("#92400E");
                                                c.Item()
                                                    .PaddingTop(2)
                                                    .Text(
                                                        $"Your subscription will automatically renew on {nextRenewalDate}."
                                                    )
                                                    .FontSize(9)
                                                    .FontColor("#78350F");
                                            });
                                    });
                            }

                            // Payment Confirmation
                            column
                                .Item()
                                .PaddingTop(16)
                                .Background("#F0FDF4")
                                .Border(1)
                                .BorderColor("#BBF7D0")
                                .Padding(14)
                                .Row(r =>
                                {
                                    r.ConstantItem(24)
                                        .AlignMiddle()
                                        .Text("✓")
                                        .FontSize(16)
                                        .FontColor(SuccessGreen);
                                    r.RelativeItem()
                                        .AlignMiddle()
                                        .PaddingLeft(8)
                                        .Column(c =>
                                        {
                                            c.Item()
                                                .Text("Payment Successful")
                                                .FontSize(11)
                                                .SemiBold()
                                                .FontColor("#065F46");
                                            c.Item()
                                                .PaddingTop(2)
                                                .Text(
                                                    $"Processed on {paymentDate:MMM dd, yyyy}. Thank you for subscribing."
                                                )
                                                .FontSize(9)
                                                .FontColor("#166534");
                                        });
                                });

                            column
                                .Item()
                                .PaddingTop(12)
                                .Text(text =>
                                {
                                    text.Span("Reference: ").FontSize(8).FontColor(TextMuted);
                                    text.Span(paymentIntentId).FontSize(8).FontColor(TextSecondary);
                                });
                        });

                    // ── Footer — Tenant branded ──
                    page.Footer()
                        .BorderTop(1)
                        .BorderColor(BorderColor)
                        .Padding(16)
                        .PaddingHorizontal(30)
                        .Row(row =>
                        {
                            row.RelativeItem()
                                .Column(col =>
                                {
                                    col.Item()
                                        .Text($"{brandName} — Payment Receipt")
                                        .FontSize(8)
                                        .SemiBold()
                                        .FontColor(headerOnLight);
                                    col.Item()
                                        .PaddingTop(2)
                                        .Text(
                                            "This is a system-generated receipt. No signature required."
                                        )
                                        .FontSize(7)
                                        .FontColor(TextMuted);
                                });
                            row.ConstantItem(80)
                                .AlignRight()
                                .AlignBottom()
                                .Text(text =>
                                {
                                    text.Span("Page ").FontSize(8).FontColor(TextMuted);
                                    text.CurrentPageNumber().FontSize(8).FontColor(TextSecondary);
                                    text.Span(" / ").FontSize(8).FontColor(TextMuted);
                                    text.TotalPages().FontSize(8).FontColor(TextSecondary);
                                });
                        });
                });
            })
            .GeneratePdf();
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TENANT INPUT SANITIZERS
    //  Everything below guards a boundary where unconstrained tenant free text is
    //  rendered to an audience that is not ours and cannot be warned.
    // ════════════════════════════════════════════════════════════════════════════

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;

    /// <summary>
    /// Colors are interpolated unquoted into <c>style</c> attributes, so a value such as
    /// <c>red; background-image: url(https://…)</c> would become a tracker pointed at the tenant's
    /// own end users. The same value also reaches QuestPDF, which throws on a malformed color —
    /// and the caller swallows that into an email with no receipt attached.
    /// </summary>
    private static string SafeColor(string? value, string fallback)
    {
        if (value is null || !HexColorRegex().IsMatch(value))
            return fallback;

        // Expanded to six digits: QuestPDF hex is alpha-first (#AARRGGBB), which makes shorthand
        // ambiguous there in a way it is not in CSS.
        return value.Length == 4
            ? $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}"
            : value;
    }

    /// <summary>
    /// A brand colour chosen as a FILL is not automatically legible as TEXT on a light surface:
    /// Signal Lime is 1.19:1 on white, and a receipt that renders its "BILLED TO" label in it
    /// loses that label entirely. Returns the brand colour when it already clears WCAG AA, the
    /// canonical Accent Text Light for SCRIPE's own default, and otherwise darkens the tenant's
    /// own hue until it passes so their brand still reads.
    /// </summary>
    private static string TextOnLight(string hex)
    {
        if (string.Equals(hex, DefaultPrimary, StringComparison.OrdinalIgnoreCase))
            return DefaultPrimaryOnLight;

        var (r, g, b) = ParseHex(hex);

        // Scale toward black until the WCAG AA 4.5:1 threshold against white is met. Multiplicative
        // steps preserve the hue ratio, so the tenant's colour darkens rather than turning grey.
        for (var i = 0; i < 24 && ContrastOnWhite(r, g, b) < 4.5; i++)
            (r, g, b) = ((int)(r * 0.9), (int)(g * 0.9), (int)(b * 0.9));

        return $"#{r:X2}{g:X2}{b:X2}";
    }

    // Ink luminance is computed once from the constant rather than hand-derived, so it can never
    // silently drift out of sync with the Ink hex value above.
    private static readonly double InkLuminance = RelativeLuminance(0x0D, 0x0D, 0x0E);

    /// <summary>
    /// Picks whichever of Ink/White contrasts more against a FILL colour — this is the header,
    /// button and PDF-header text that sits directly on <paramref name="primaryColor"/> itself,
    /// not on the white card (that's <see cref="TextOnLight"/>). A tenant who picks a pale or
    /// near-white brand colour previously still got white text here, which is unreadable; this
    /// generalizes the SCRIPE-default-only special case that used to guard against it.
    /// </summary>
    private static string ForegroundFor(string primaryColor)
    {
        var (r, g, b) = ParseHex(primaryColor);
        var fillLuminance = RelativeLuminance(r, g, b);

        var inkContrast = ContrastRatio(fillLuminance, InkLuminance);
        var whiteContrast = ContrastRatio(fillLuminance, 1.0);

        return inkContrast >= whiteContrast ? Ink : White;
    }

    /// <summary>WCAG 2.1 contrast ratio between two relative luminances.</summary>
    private static double ContrastRatio(double luminanceA, double luminanceB)
    {
        var lighter = Math.Max(luminanceA, luminanceB);
        var darker = Math.Min(luminanceA, luminanceB);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static (int R, int G, int B) ParseHex(string hex) =>
        (
            Convert.ToInt32(hex.Substring(1, 2), 16),
            Convert.ToInt32(hex.Substring(3, 2), 16),
            Convert.ToInt32(hex.Substring(5, 2), 16)
        );

    private static double ContrastOnWhite(int r, int g, int b) =>
        1.05 / (RelativeLuminance(r, g, b) + 0.05);

    /// <summary>WCAG 2.1 relative luminance.</summary>
    private static double RelativeLuminance(int r, int g, int b)
    {
        static double Channel(int v)
        {
            var c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(r)) + (0.7152 * Channel(g)) + (0.0722 * Channel(b));
    }

    /// <summary>
    /// Only an absolute https URL may reach the <c>src</c> attribute. A relative path, a
    /// <c>javascript:</c> or a <c>data:</c> URI falls back to no logo, which renders the text
    /// wordmark instead. Cleartext http is excluded deliberately: mail clients block or proxy
    /// it, so it buys nothing a dev host could use.
    /// </summary>
    private static string? SafeLogoUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return
            Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            ? uri.AbsoluteUri
            : null;
    }

    /// <summary>
    /// The attachment name becomes the MIME <c>Content-Disposition</c> filename, so path
    /// separators, CR/LF and a second extension all have to be gone before it is handed to
    /// <c>System.Net.Mail.Attachment</c>. Returns an empty string when nothing survives.
    /// </summary>
    private static string SafeFileNameBrand(string brandName)
    {
        var stripped = FileNameUnsafeRegex().Replace(brandName, " ");
        var collapsed = WhitespaceRegex().Replace(stripped, " ").Trim();

        return collapsed.Length > MaxFileNameBrandLength
            ? collapsed[..MaxFileNameBrandLength].TrimEnd()
            : collapsed;
    }

    private static string SingleLine(string value) => WhitespaceRegex().Replace(value, " ").Trim();

    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"[^A-Za-z0-9 _-]")]
    private static partial Regex FileNameUnsafeRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
