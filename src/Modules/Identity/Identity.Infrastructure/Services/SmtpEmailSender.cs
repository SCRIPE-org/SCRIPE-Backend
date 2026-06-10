using System.Net;
using System.Net.Mail;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Identity.Infrastructure.Services;

/// <summary>
/// SMTP email sender implementation.
/// Built-in templates use the SCRIPE brand design system (<see cref="ScripeEmailTheme"/>):
/// deep-space dark canvas, neon violet→blue gradient accents, and the SCRIPE logo
/// served from the configured frontend ({FrontendBaseUrl}/app-logo.png).
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly string? _logoUrl;

    public SmtpEmailSender(
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        ILogger<SmtpEmailSender> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        await SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    )
    {
        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.User, _settings.Pass),
        };

        var message = new MailMessage
        {
            From = new MailAddress(_settings.FromEmail, _settings.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = true,
        };
        message.To.Add(recipient);

        // Add CC recipients
        if (cc != null)
        {
            foreach (var addr in cc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.CC.Add(addr.Trim());
            }
        }

        // Add BCC recipients
        if (bcc != null)
        {
            foreach (var addr in bcc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.Bcc.Add(addr.Trim());
            }
        }

        // Add attachments
        if (attachments != null)
        {
            foreach (var att in attachments)
            {
                var stream = new MemoryStream(att.Content);
                message.Attachments.Add(new Attachment(stream, att.FileName, att.ContentType));
            }
        }

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Email sent to {To} (CC: {CcCount}, BCC: {BccCount}, Attachments: {AttCount}) with subject: {Subject}",
                recipient,
                message.CC.Count,
                message.Bcc.Count,
                message.Attachments.Count,
                subject
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {To}", recipient);
            throw;
        }
    }

    public async Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, body) = GetTemplate(templateName, templateData);
        await SendEmailAsync(recipient, subject, body, cancellationToken);
    }

    private (string Subject, string Body) GetTemplate(
        string templateName,
        IDictionary<string, string> data
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var code = data.TryGetValue("Code", out var c) ? c : "";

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
                    expiryNote: "⏳ This code expires in <strong>10 minutes</strong>. Never share it with anyone.",
                    preheader: "Your email verification code is inside."
                )
            ),
            "PasswordReset" => (
                "Reset your password — SCRIPE",
                BuildCodeEmail(
                    title: "Password reset code",
                    tagline: "A secure code to get you back in",
                    userName: userName,
                    intro: "We received a request to reset your SCRIPE password. Use the verification code below to complete the reset:",
                    code: code,
                    expiryNote: "⏳ This code expires in <strong>10 minutes</strong>. If you didn't request a reset, you can safely ignore this email — your password will not change.",
                    preheader: "Your password reset code is inside."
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
                    expiryNote: "⏳ This code expires in <strong>10 minutes</strong>. If you didn't make this request, you can safely ignore this email.",
                    preheader: "Your SCRIPE signup verification code is inside."
                )
            ),
            "AccountSetup" => BuildAccountSetupTemplate(data),
            "PaymentLink" => BuildPaymentLinkTemplate(data),
            "trial_welcome" => BuildTrialTemplate(
                data,
                "Welcome to your trial! 🚀",
                "Your trial has started — explore everything your plan has to offer and make the most of it. We're glad you're here.",
                EmailTone.Brand
            ),
            "trial_midpoint" => BuildTrialTemplate(
                data,
                "How's your trial going?",
                "You're halfway through your trial. We hope you're enjoying the experience! If you have any questions, we're here to help.",
                EmailTone.Brand
            ),
            "trial_3days_left" => BuildTrialTemplate(
                data,
                "Your trial ends in 3 days",
                "Your trial is almost over — just 3 days left. Upgrade now to keep uninterrupted access to all your features and data.",
                EmailTone.Warning
            ),
            "trial_last_day" => BuildTrialTemplate(
                data,
                "Last day of your trial!",
                "Today is the final day of your trial. Upgrade now to continue with full access — everything you've set up will be preserved.",
                EmailTone.Warning
            ),
            "trial_expired" => BuildTrialTemplate(
                data,
                "Your trial has ended",
                "Your trial period has ended — but don't worry, your data is safe. Upgrade anytime to restore full access to all features.",
                EmailTone.Danger
            ),
            "trial_reengagement" => BuildTrialTemplate(
                data,
                "We miss you! 💜",
                "It's been a while since your trial ended. We've been shipping new features and would love to have you back — come see what's new!",
                EmailTone.Brand
            ),
            "MagicLinkLogin" => BuildMagicLinkTemplate(data),
            "PasswordResetMagicLink" => BuildPasswordResetMagicLinkTemplate(data),
            _ => (
                "Notification — SCRIPE",
                Page(
                    "You have a notification",
                    "A message from SCRIPE",
                    P($"You have a new notification from SCRIPE. Reference: {Strong(code)}"),
                    _logoUrl
                )
            ),
        };
    }

    /// <summary>Shared layout for all OTP/verification-code emails.</summary>
    private string BuildCodeEmail(
        string title,
        string tagline,
        string userName,
        string intro,
        string code,
        string expiryNote,
        string preheader
    ) =>
        Page(
            title,
            tagline,
            P($"Hi {Strong(userName)},")
                + P(intro)
                + CodeBox(code)
                + Callout(expiryNote)
                + Muted("Sent by SCRIPE Security. Never share this code — our team will never ask for it."),
            _logoUrl,
            preheader: preheader
        );

    private (string Subject, string Body) BuildMagicLinkTemplate(IDictionary<string, string> data)
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var magicLinkUrl = data.TryGetValue("MagicLinkUrl", out var url) ? url : "#";
        var expiryMinutes = data.TryGetValue("ExpiryMinutes", out var exp) ? exp : "10";
        var workspaceCount = data.TryGetValue("WorkspaceCount", out var count) ? count : "1";

        var workspaceText = int.TryParse(workspaceCount, out var wc) && wc > 1
            ? $"access your {wc} workspaces"
            : "sign in to your workspace";

        return (
            "Your magic sign-in link ✨ — SCRIPE",
            Page(
                "Sign in with a tap ✨",
                "Instant passwordless authentication",
                P($"Hi {Strong(userName)},")
                    + P($"We received a request to sign in to SCRIPE with a magic link. Click the button below to {workspaceText} instantly — no password needed.")
                    + Button(magicLinkUrl, "Sign In Instantly")
                    + LinkFallback(magicLinkUrl)
                    + Callout($"⏳ This link expires in <strong>{expiryMinutes} minutes</strong> and can only be used once.")
                    + Muted("Didn't request this link? You can safely ignore this email — no one can sign in without it."),
                _logoUrl,
                preheader: "Your one-tap sign-in link is inside."
            )
        );
    }

    private (string Subject, string Body) BuildPaymentLinkTemplate(IDictionary<string, string> data)
    {
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Organization";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Subscription";
        var paymentUrl = data.TryGetValue("PaymentUrl", out var pu) ? pu : "#";
        var amount = data.TryGetValue("Amount", out var am) ? am : "—";
        var currency = data.TryGetValue("Currency", out var cu) ? cu : "USD";
        var billingCycle = data.TryGetValue("BillingCycle", out var bc) ? bc : "Monthly";
        // Note: QR code is intentionally NOT included in email templates.
        // Base64 data URIs are blocked by Gmail, Outlook, Apple Mail, and most clients.
        // QR codes are still available via the API response for in-app display.

        return (
            $"Complete your payment — {editionName}",
            Page(
                "One step from launch 💳",
                "Complete your payment to activate your subscription",
                P($"Hi,<br/>A subscription to {Em(editionName)} has been set up for {Strong(tenantName)}. Complete the payment below to activate your plan:")
                    + Card(
                        Rows(
                            Row("Plan", editionName),
                            Row("Billing Cycle", billingCycle),
                            Row("Amount", $"{amount} {currency}", highlight: true)
                        ),
                        "Order Summary"
                    )
                    + Button(paymentUrl, "Complete Payment →")
                    + LinkFallback(paymentUrl)
                    + Muted("If you didn't expect this email, please contact your administrator."),
                _logoUrl,
                preheader: $"Complete your {editionName} payment to activate your plan."
            )
        );
    }

    private (string Subject, string Body) BuildTrialTemplate(
        IDictionary<string, string> data,
        string headline,
        string message,
        EmailTone tone
    )
    {
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Trial Plan";
        var daysRemaining = data.TryGetValue("DaysRemaining", out var dr) ? dr : "—";
        var trialEndDate = data.TryGetValue("TrialEndDate", out var ted) ? ted : "soon";

        return (
            headline,
            Page(
                headline,
                "Your SCRIPE trial status",
                P(message)
                    + Card(
                        Rows(
                            Row("Plan", editionName),
                            Row("Days Remaining", daysRemaining, highlight: true),
                            Row("Trial Ends", trialEndDate)
                        ),
                        "Trial Summary"
                    )
                    + Callout(
                        "💡 Upgrading keeps everything exactly as you've set it up — your data, your team, your configuration.",
                        tone
                    )
                    + Muted("Contact your administrator to upgrade your plan."),
                _logoUrl,
                preheader: $"{editionName}: {daysRemaining} day(s) remaining in your trial."
            )
        );
    }

    private (string Subject, string Body) BuildPasswordResetMagicLinkTemplate(
        IDictionary<string, string> data
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var resetLink = data.TryGetValue("ResetLink", out var rl) ? rl : "#";
        var expiryMinutes = data.TryGetValue("ExpiresInMinutes", out var exp) ? exp : "10";

        return (
            "Reset your password — SCRIPE",
            Page(
                "Reset your password",
                "A secure one-click reset link",
                P($"Hi {Strong(userName)},")
                    + P("We received a request to reset your SCRIPE password. Click the button below to choose a new one:")
                    + Button(resetLink, "Reset My Password")
                    + LinkFallback(resetLink)
                    + Callout($"⏳ This link expires in <strong>{expiryMinutes} minutes</strong> and can only be used once.")
                    + Muted("Didn't request a reset? You can safely ignore this email — your password will not change."),
                _logoUrl,
                preheader: "Your secure password reset link is inside."
            )
        );
    }

    private (string Subject, string Body) BuildAccountSetupTemplate(
        IDictionary<string, string> data
    )
    {
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Organization";
        var username = data.TryGetValue("Username", out var un) ? un : "admin";
        var setupUrl = data.TryGetValue("SetupUrl", out var su) ? su : "#";
        var expiryHours = data.TryGetValue("ExpiryHours", out var eh) ? eh : "24";

        return (
            $"Set up your account — {tenantName}",
            Page(
                $"Welcome to {tenantName} 🚀",
                "Your administrator account is ready to be activated",
                P($"Hi {Strong(username)},")
                    + P("An administrator account has been created for you. Click the button below to set your password and activate your account:")
                    + Button(setupUrl, "Activate My Account →")
                    + LinkFallback(setupUrl)
                    + Callout($"⏳ This link expires in <strong>{expiryHours} hours</strong>. If it expires, your administrator can resend the invitation.")
                    + Muted("If you didn't expect this email, you can safely ignore it."),
                _logoUrl,
                preheader: $"Activate your {tenantName} administrator account."
            )
        );
    }
}
