// FILE-EXCEPTION: file length

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Documents;
using Core.Application.Events;
using Entitlements.Application.Emails;
using Entitlements.Application.Services;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// Handles <see cref="CustomerAccountSubscriptionActivatedByPaymentEvent"/>: sends a tenant-branded payment
/// confirmation email with a synchronous PDF receipt generated via <see cref="IDocumentGenerationService"/>
/// to the end user who subscribed.
///
/// This email is sent FROM the tenant TO their end user; all branding comes from tenant settings
/// with zero platform references for non-internal tenants. Failures are logged and never crash the payment flow.
/// </summary>
public sealed partial class CustomerAccountSubscriptionPaymentEmailHandler
    : IDomainEventHandler<CustomerAccountSubscriptionActivatedByPaymentEvent>
{
    private const string DefaultPrimary = "#C6FF00";
    private const string DefaultSecondary = "#3F4347";
    private const string Ink = "#0D0D0E";
    private const string White = "#FFFFFF";
    private const string DefaultPrimaryOnLight = "#4C6200";
    private const int MaxFileNameBrandLength = 40;

    private static readonly double InkLuminance = RelativeLuminance(0x0D, 0x0D, 0x0E);

    private readonly ICustomerAccountInfoResolver _customerAccountInfoResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantPlanRepository _planRepo;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ILogger<CustomerAccountSubscriptionPaymentEmailHandler> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountSubscriptionPaymentEmailHandler"/>.
    /// </summary>
    public CustomerAccountSubscriptionPaymentEmailHandler(
        ICustomerAccountInfoResolver customerAccountInfoResolver,
        ITenantInfoResolver tenantInfoResolver,
        ITenantPlanRepository planRepo,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        ICurrentUser currentUser,
        IDocumentGenerationService documentGenerationService,
        ILogger<CustomerAccountSubscriptionPaymentEmailHandler> logger
    )
    {
        _customerAccountInfoResolver = customerAccountInfoResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _planRepo = planRepo;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _currentUser = currentUser;
        _documentGenerationService = documentGenerationService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Handle(
        DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        try
        {
            _logger.LogInformation(
                "Processing subscription email for Sub {SubId} (CustomerAccount: {CustomerAccountId}, Tenant: {TenantId})",
                @event.CustomerAccountSubscriptionId,
                @event.CustomerAccountId,
                @event.TenantId
            );

            var customerAccountInfo = await _customerAccountInfoResolver.GetByIdAsync(@event.CustomerAccountId, ct);
            if (customerAccountInfo == null || string.IsNullOrWhiteSpace(customerAccountInfo.Email))
            {
                _logger.LogWarning("No email for CustomerAccount {CustomerAccountId}, skipping", @event.CustomerAccountId);
                return;
            }

            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(@event.TenantId, ct);
            var brandName = tenantInfo?.CompanyName ?? tenantInfo?.Name ?? "Your Organization";
            var tenantCode = tenantInfo?.Code ?? string.Empty;
            var primaryColor = SafeColor(tenantInfo?.PrimaryColor, DefaultPrimary);
            var secondaryColor = SafeColor(tenantInfo?.SecondaryColor, DefaultSecondary);
            var primaryForeground = ForegroundFor(primaryColor);
            var logoUrl = SafeLogoUrl(tenantInfo?.LogoUrl);

            var rtl = string.Equals(
                _currentUser.Language,
                "ar",
                StringComparison.OrdinalIgnoreCase
            );
            var locale = rtl ? "ar" : "en";

            var plan = await _planRepo.GetByIdAsync(@event.TenantPlanId, ct);
            var planName = rtl
                ? (plan?.DisplayNameAr ?? plan?.DisplayNameEn ?? plan?.Name ?? "خطة الاشتراك")
                : (plan?.DisplayNameEn ?? plan?.Name ?? "Subscription Plan");

            var billingCycleDisplay = EntitlementsTransactionalDocumentMapper.LocalizeBillingCycle(
                @event.BillingCycle,
                rtl
            );

            var receiptNumber =
                $"RCT-{DateTime.UtcNow:yyyyMMdd}-{@event.CustomerAccountSubscriptionId.ToString()[..8].ToUpperInvariant()}";
            var currency = @event.Currency.ToUpperInvariant();
            var amountFormatted = $"{@event.AmountPaid:N2}";
            var paymentDate = DateTime.UtcNow;

            string? nextRenewalDate = @event.BillingCycle switch
            {
                "Monthly" => FormatDisplayDate(paymentDate.AddMonths(1), rtl),
                "Yearly" => FormatDisplayDate(paymentDate.AddYears(1), rtl),
                "Lifetime" => null,
                _ => FormatDisplayDate(paymentDate.AddMonths(1), rtl),
            };

            var dashboardUrl =
                tenantInfo != null
                    ? await _urlResolver.GetTenantUrlAsync(
                        @event.TenantId,
                        tenantCode,
                        "dashboard",
                        ct
                    )
                    : _urlResolver.GetPlatformUrl("dashboard");

            var fileNameBrand = SafeFileNameBrand(brandName);
            var attachmentName =
                fileNameBrand.Length > 0
                    ? $"{fileNameBrand}-Receipt-{receiptNumber}.pdf"
                    : $"Receipt-{receiptNumber}.pdf";

            byte[]? pdfBytes = null;
            try
            {
                var receiptModel = EntitlementsTransactionalDocumentMapper.BuildPaymentReceiptModel(
                    receiptNumber: receiptNumber,
                    paymentDateUtc: paymentDate,
                    userName: customerAccountInfo.Name,
                    userEmail: customerAccountInfo.Email,
                    issuerBrandName: brandName,
                    tenantCode: tenantCode,
                    tenantCountryCode: tenantInfo?.CountryCode,
                    planName: planName,
                    billingCycleDisplay: billingCycleDisplay,
                    amountPaid: @event.AmountPaid,
                    currencyCode: currency,
                    nextRenewalDateDisplay: nextRenewalDate,
                    paymentIntentId: @event.PaymentIntentId,
                    locale: locale,
                    isInternalTenant: tenantInfo?.IsInternal == true
                );

                var pdfResult = await _documentGenerationService.GenerateTransactionalDocumentAsync(
                    new TransactionalDocumentRequest(
                        TenantId: @event.TenantId,
                        Locale: locale,
                        Model: receiptModel,
                        Format: DocumentFormat.Pdf,
                        FileNameOverride: attachmentName,
                        PreferTenantBranding: true
                    ),
                    ct
                );

                if (pdfResult.IsSuccess)
                {
                    pdfBytes = pdfResult.Value.Content;
                }
                else
                {
                    _logger.LogWarning(
                        "PDF generation failed for Sub {SubId}: {ErrorCode} - {ErrorMessage}",
                        @event.CustomerAccountSubscriptionId,
                        pdfResult.Error.Code,
                        pdfResult.Error.Message
                    );
                }
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(
                    pdfEx,
                    "PDF generation failed for Sub {SubId}",
                    @event.CustomerAccountSubscriptionId
                );
            }

            var subject = rtl
                ? $"تأكيد الاشتراك — أهلاً بك في {SingleLine(planName)}!"
                : $"Subscription Confirmed — Welcome to {SingleLine(planName)}!";

            var brand = new TenantBrandPalette(
                primaryColor,
                secondaryColor,
                primaryForeground,
                logoUrl,
                Html(brandName)
            );

            var body = BuildConfirmationEmail(
                customerAccountInfo.Name,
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

            var attachments =
                pdfBytes != null
                    ? new[] { new EmailAttachment(attachmentName, pdfBytes, "application/pdf") }
                    : Array.Empty<EmailAttachment>();

            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(
                    recipient: customerAccountInfo.Email,
                    subject: subject,
                    body: body,
                    cc: null,
                    bcc: null,
                    attachments: attachments,
                    cancellationToken: ct
                );

            _logger.LogInformation(
                "Subscription email sent for subscription {SubscriptionId} (Receipt: {Receipt})",
                @event.CustomerAccountSubscriptionId,
                receiptNumber
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed subscription email for Sub {SubId}",
                @event.CustomerAccountSubscriptionId
            );
        }
    }

    private static string FormatDisplayDate(DateTime dateUtc, bool rtl) =>
        rtl
            ? dateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : dateUtc.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture);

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
        {
            detailRows.Add(
                TenantBrandedEmailTheme.Row(
                    "Next Renewal",
                    Html(nextRenewalDate),
                    rtl,
                    isLast: true
                )
            );
        }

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
            paymentDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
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

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;

    private static string SafeColor(string? value, string fallback)
    {
        if (value is null || !HexColorRegex().IsMatch(value))
            return fallback;

        return value.Length == 4
            ? $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}"
            : value;
    }

    private static string TextOnLight(string hex)
    {
        if (string.Equals(hex, DefaultPrimary, StringComparison.OrdinalIgnoreCase))
            return DefaultPrimaryOnLight;

        var (r, g, b) = ParseHex(hex);
        for (var i = 0; i < 24 && ContrastOnWhite(r, g, b) < 4.5; i++)
            (r, g, b) = ((int)(r * 0.9), (int)(g * 0.9), (int)(b * 0.9));

        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private static string ForegroundFor(string primaryColor)
    {
        var (r, g, b) = ParseHex(primaryColor);
        var fillLuminance = RelativeLuminance(r, g, b);
        var inkContrast = ContrastRatio(fillLuminance, InkLuminance);
        var whiteContrast = ContrastRatio(fillLuminance, 1.0);
        return inkContrast >= whiteContrast ? Ink : White;
    }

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

    private static double RelativeLuminance(int r, int g, int b)
    {
        static double Channel(int v)
        {
            var c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(r)) + (0.7152 * Channel(g)) + (0.0722 * Channel(b));
    }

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
