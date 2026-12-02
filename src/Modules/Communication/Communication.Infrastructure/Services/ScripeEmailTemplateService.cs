using System.Net;
using System.Text.RegularExpressions;
using Core.Application.Emails;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Thread-safe singleton/scoped service that renders SCRIPE's transactional email templates
/// with full dark/light adaptive styling, RTL support, HTML escaping, URL scheme validation,
/// and plain-text alternatives that preserve CTA URLs and table cell boundaries.
/// </summary>
public sealed partial class ScripeEmailTemplateService : IScripeEmailTemplateService
{
    public string BuildPlainTextAlternative(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var withoutHead = HeadRx().Replace(html, string.Empty);
        var withoutMso = MsoConditionalRx().Replace(withoutHead, string.Empty);
        var withoutPreheader = HiddenPreheaderRx().Replace(withoutMso, string.Empty);
        var withoutComments = CommentRx().Replace(withoutPreheader, string.Empty);

        var withLinks = AnchorHrefRx()
            .Replace(
                withoutComments,
                match =>
                {
                    var href = WebUtility.HtmlDecode(match.Groups["href"].Value).Trim();
                    var label = TagRx().Replace(match.Groups["label"].Value, string.Empty).Trim();
                    var decodedLabel = WebUtility.HtmlDecode(label);
                    if (
                        string.IsNullOrWhiteSpace(href)
                        || href == "#"
                        || decodedLabel.Contains(href, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return decodedLabel;
                    }
                    return string.IsNullOrWhiteSpace(decodedLabel)
                        ? href
                        : $"{decodedLabel} ({href})";
                }
            );

        var withCellGaps = CellBoundaryRx().Replace(withLinks, ": ");
        var withBreaks = BlockBreakRx().Replace(withCellGaps, "\n");
        var withoutTags = TagRx().Replace(withBreaks, string.Empty);
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return BlankRunRx().Replace(decoded, "\n\n").Trim();
    }

    /// <summary>
    /// Renders a named transactional email template, sanitizing the resulting subject line against CR/LF injection.
    /// </summary>
    public (string Subject, string HtmlBody, string PlainTextBody) Render(
        string templateName,
        IDictionary<string, string> templateData,
        string? logoUrl = null
    )
    {
        var (subject, htmlBody) = GetTemplate(templateName, templateData, logoUrl);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        var plainText = BuildPlainTextAlternative(htmlBody);
        return (safeSubject, htmlBody, plainText);
    }

    private (string Subject, string Body) GetTemplate(
        string templateName,
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = GetOrDefault(data, "UserName", "User", "Username");
        var code = GetOrDefault(data, "Code", string.Empty);
        var expiryMinutes = ResolveExpiryMinutes(data);

        return templateName switch
        {
            "EmailVerification" => (
                "Verify your email address — SCRIPE",
                BuildCodeEmail(
                    title: "Verify your email",
                    tagline: "One quick step to secure your account",
                    userName: userName,
                    intro: "Use the verification code below to confirm your email address:",
                    code: code,
                    expiryNote: $"⏳ This code expires in <strong>{H(expiryMinutes)} minutes</strong>. Never share it with anyone.",
                    preheader: "Your email verification code is inside.",
                    logoUrl: logoUrl
                )
            ),
            "PasswordReset" => (
                IsArabic(data)
                    ? "إعادة تعيين كلمة المرور — SCRIPE"
                    : "Reset your password — SCRIPE",
                IsArabic(data)
                    ? BuildCodeEmailAr(
                        title: "رمز إعادة تعيين كلمة المرور",
                        tagline: "رمز آمن لاستعادة الوصول إلى حسابك",
                        userName: userName,
                        intro: "تلقينا طلبًا لإعادة تعيين كلمة المرور الخاصة بحسابك في SCRIPE. استخدم رمز التحقق أدناه لإتمام العملية:",
                        code: code,
                        expiryNote: $"⏳ تنتهي صلاحية هذا الرمز خلال <strong>{H(expiryMinutes)} دقيقة</strong>. إذا لم تطلب إعادة التعيين، يمكنك تجاهل هذه الرسالة بأمان — لن تتغير كلمة المرور.",
                        preheader: "رمز إعادة تعيين كلمة المرور الخاص بك بالداخل.",
                        logoUrl: logoUrl
                    )
                    : BuildCodeEmail(
                        title: "Password reset code",
                        tagline: "A secure code to get you back in",
                        userName: userName,
                        intro: "We received a request to reset your SCRIPE password. Use the verification code below to complete the reset:",
                        code: code,
                        expiryNote: $"⏳ This code expires in <strong>{H(expiryMinutes)} minutes</strong>. If you didn't request a reset, you can safely ignore this email — your password will not change.",
                        preheader: "Your password reset code is inside.",
                        logoUrl: logoUrl
                    )
            ),
            "SignupVerification" => (
                "Verify your email address — SCRIPE",
                BuildCodeEmail(
                    title: "Welcome to SCRIPE 👋",
                    tagline: "Let's verify your email to get started",
                    userName: userName,
                    intro: "Thanks for starting your signup with SCRIPE. Enter the 6-digit code below to verify your email address:",
                    code: code,
                    expiryNote: $"⏳ This code expires in <strong>{H(expiryMinutes)} minutes</strong>. If you didn't make this request, you can safely ignore this email.",
                    preheader: "Your SCRIPE signup verification code is inside.",
                    logoUrl: logoUrl
                )
            ),
            "AccountSetup" => BuildAccountSetupTemplate(data, logoUrl),
            "PaymentLink" => BuildPaymentLinkTemplate(data, logoUrl),
            "trial_welcome" => BuildTrialTemplate(
                data,
                "Welcome to your trial! 🚀",
                "Your trial has started — explore everything your plan has to offer and make the most of it. We're glad you're here.",
                EmailTone.Brand,
                logoUrl
            ),
            "trial_midpoint" => BuildTrialTemplate(
                data,
                "How's your trial going?",
                "You're halfway through your trial. We hope you're enjoying the experience! If you have any questions, we're here to help.",
                EmailTone.Brand,
                logoUrl
            ),
            "trial_3days_left" => BuildTrialTemplate(
                data,
                "Your trial ends in 3 days",
                "Your trial is almost over — just 3 days left. Upgrade now to keep uninterrupted access to all your features and data.",
                EmailTone.Warning,
                logoUrl
            ),
            "trial_last_day" => BuildTrialTemplate(
                data,
                "Last day of your trial!",
                "Today is the final day of your trial. Upgrade now to continue with full access — everything you've set up will be preserved.",
                EmailTone.Warning,
                logoUrl
            ),
            "trial_expired" => BuildTrialTemplate(
                data,
                "Your trial has ended",
                "Your trial period has ended — but don't worry, your data is safe. Upgrade anytime to restore full access to all features.",
                EmailTone.Danger,
                logoUrl
            ),
            "trial_reengagement" => BuildTrialTemplate(
                data,
                "We miss you! 💜",
                "It's been a while since your trial ended. We've been shipping new features and would love to have you back — come see what's new!",
                EmailTone.Brand,
                logoUrl
            ),
            "trial_generic" => BuildTrialTemplate(
                data,
                "Your trial update",
                "Here's an update on your SCRIPE trial. Check your trial status and remaining time below.",
                EmailTone.Brand,
                logoUrl
            ),
            "MagicLinkLogin" => BuildMagicLinkTemplate(data, logoUrl),
            "PasswordResetMagicLink" => BuildPasswordResetMagicLinkTemplate(data, logoUrl),
            "WelcomeSelfService" => BuildWelcomeSelfServiceTemplate(data, logoUrl),
            "SignupCheckoutCreated" => BuildSignupCheckoutCreatedTemplate(data, logoUrl),
            "SignupCheckoutCompleted" => BuildSignupCheckoutCompletedTemplate(data, logoUrl),
            "SignupContactSales" => BuildSignupContactSalesTemplate(data, logoUrl),
            "PasswordChanged" => BuildPasswordChangedTemplate(data, logoUrl),
            "SecurityAlert" => BuildSecurityAlertTemplate(data, logoUrl),

            _ => (
                "Notification — SCRIPE",
                Page(
                    "You have a notification",
                    "A message from SCRIPE",
                    P($"You have a new notification from SCRIPE. Reference: {Strong(H(code))}"),
                    logoUrl
                )
            ),
        };
    }

    private static string GetOrDefault(
        IDictionary<string, string> data,
        string key,
        string fallback,
        string? alternateKey = null
    )
    {
        if (data.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
            return val.Trim();

        if (
            alternateKey is not null
            && data.TryGetValue(alternateKey, out var altVal)
            && !string.IsNullOrWhiteSpace(altVal)
        )
        {
            return altVal.Trim();
        }

        return fallback;
    }

    private static string SafeUrl(
        IDictionary<string, string> data,
        string key,
        string? altKey = null
    )
    {
        var raw = GetOrDefault(data, key, "#", altKey);
        return H(EmailSecurityPolicies.SafeHttpUrl(raw));
    }

    private static string ResolveExpiryMinutes(IDictionary<string, string> data) =>
        GetOrDefault(data, "ExpiresInMinutes", "10", "ExpiryMinutes");

    private static bool IsArabic(IDictionary<string, string> data) =>
        data.TryGetValue("Language", out var lang)
        && lang.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(
        "<head[\\s\\S]*?</head>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex HeadRx();

    [GeneratedRegex(
        "<!--\\[if\\s+mso\\]>[\\s\\S]*?<!\\[endif\\]-->",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MsoConditionalRx();

    [GeneratedRegex(
        "<div[^>]*display\\s*:\\s*none[^>]*>[\\s\\S]*?</div>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex HiddenPreheaderRx();

    [GeneratedRegex("<!--[\\s\\S]*?-->", RegexOptions.Compiled)]
    private static partial Regex CommentRx();

    [GeneratedRegex(
        "<a\\b[^>]*\\bhref\\s*=\\s*[\"'](?<href>[^\"']+)[\"'][^>]*>(?<label>[\\s\\S]*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AnchorHrefRx();

    [GeneratedRegex(
        "</t[dh]>\\s*<t[dh]\\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex CellBoundaryRx();

    [GeneratedRegex(
        "</(p|div|tr|table|h1|h2|h3|li)>|<br\\s*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex BlockBreakRx();

    [GeneratedRegex("<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex TagRx();

    [GeneratedRegex(@"[ \t]*\n[ \t]*(\n[ \t]*)+", RegexOptions.Compiled)]
    private static partial Regex BlankRunRx();
}
