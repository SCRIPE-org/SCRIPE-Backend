// FILE-EXCEPTION: file length
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Communication.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Communication.Infrastructure.Services;

/// <summary>
/// SMTP email sender implementation.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly string? _logoUrl;
    private readonly (string Email, string Name)? _fromOverride;
    private readonly EmailSenderRole _role;

    public SmtpEmailSender(
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        ILogger<SmtpEmailSender> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
        _fromOverride = null;
        _role = EmailSenderRole.Default;

        // Fail closed at startup, matching CorsConfiguration's Production guard: sending SMTP
        // credentials over an unencrypted connection in production is a misconfiguration, not
        // a runtime condition to log around.
        if (
            string.Equals(_settings.Mode, "Prod", StringComparison.OrdinalIgnoreCase)
            && !_settings.EnableSsl
        )
        {
            throw new InvalidOperationException(
                "Email:EnableSsl must be true when Email:Mode is \"Prod\". Refusing to start: "
                    + "sending SMTP credentials over an unencrypted connection in production is not permitted."
            );
        }
    }

    private SmtpEmailSender(
        EmailSettings settings,
        string? logoUrl,
        ILogger<SmtpEmailSender> logger,
        (string Email, string Name) fromOverride,
        EmailSenderRole role
    )
    {
        _settings = settings;
        _logger = logger;
        _logoUrl = logoUrl;
        _fromOverride = fromOverride;
        _role = role;
    }

    /// <inheritdoc />
    public IEmailSender ForRole(EmailSenderRole role)
    {
        var roleName = role.ToString();
        var resolved = _settings.ResolveFrom(roleName);
        return new SmtpEmailSender(_settings, _logoUrl, _logger, resolved, role);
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

        var (fromEmail, fromName) = _fromOverride ?? (_settings.FromEmail, _settings.FromName);

        var message = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            // The receiving MTA writes Return-Path itself from the envelope sender on final
            // delivery — a manually-set header is inert at best. Sender drives the SMTP
            // envelope (MAIL FROM) instead, which is what a bounce mailbox actually needs.
            Sender = new MailAddress("bounce@scripe.org"),
            Subject = subject,
        };
        message.To.Add(recipient);

        if (cc != null)
        {
            foreach (var addr in cc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.CC.Add(addr.Trim());
            }
        }

        if (bcc != null)
        {
            foreach (var addr in bcc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.Bcc.Add(addr.Trim());
            }
        }

        if (attachments != null)
        {
            foreach (var att in attachments)
            {
                var stream = new MemoryStream(att.Content);
                message.Attachments.Add(new Attachment(stream, att.FileName, att.ContentType));
            }
        }

        // A text/plain alternative avoids the MIME_HTML_ONLY spam heuristic and base64
        // inflation. MailMessage auto-converts Body/IsBodyHtml into an AlternateView the
        // moment AlternateViews is non-empty, so both parts are added explicitly here — ordered
        // least- to most-preferred per RFC 2046 — instead of via Body/IsBodyHtml.
        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(
                BuildPlainTextAlternative(body),
                Encoding.UTF8,
                MediaTypeNames.Text.Plain
            )
        );
        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(body, Encoding.UTF8, MediaTypeNames.Text.Html)
        );

        // Gmail clips HTML bodies beyond a size threshold, and the clip always removes the
        // footer/unsubscribe link first. Warn rather than block — a large email is still
        // deliverable, just at risk of losing its tail.
        var bodyByteCount = Encoding.UTF8.GetByteCount(body);
        if (bodyByteCount > 60_000)
        {
            _logger.LogWarning(
                "Email body for subject \"{Subject}\" is {ByteCount} bytes, exceeding the 60KB "
                    + "budget. Gmail may clip it, removing the footer/unsubscribe link first.",
                subject,
                bodyByteCount
            );
        }

        // A user must never be able to unsubscribe from their own authentication or billing
        // mail (OTP, password reset, invoices, dunning). Lead and report mail keep it.
        if (_role != EmailSenderRole.Auth && _role != EmailSenderRole.Billing)
        {
            message.Headers.Add(
                "List-Unsubscribe",
                "<mailto:unsubscribe@scripe.org?subject=unsubscribe>, <https://scripe.org/unsubscribe>"
            );
            message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }
        message.Headers.Add("X-Mailer", "SCRIPE Platform v1.0");

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Email sent from configured sender (CC: {CcCount}, BCC: {BccCount}, Attachments: {AttCount})",
                message.CC.Count,
                message.Bcc.Count,
                message.Attachments.Count
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email");
            throw;
        }
    }

    // ── text/plain alternative ──
    //
    // Conservative, in that order: drop <head> (its <style> text content is not inside a tag
    // and would otherwise leak raw CSS into the plain-text part), drop comments (the Outlook
    // VML button branch renders as garbled markup text otherwise), turn block boundaries into
    // newlines so paragraphs/rows stay readable, strip remaining tags, then decode entities.
    private static readonly Regex HeadRx = new(
        "<head[\\s\\S]*?</head>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );
    private static readonly Regex CommentRx = new("<!--[\\s\\S]*?-->", RegexOptions.Compiled);
    private static readonly Regex BlockBreakRx = new(
        "</(p|div|tr|table|h1|h2|h3|li)>|<br\\s*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );
    private static readonly Regex TagRx = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex BlankRunRx = new(@"[ \t]*\n[ \t]*(\n[ \t]*)+", RegexOptions.Compiled);

    private static string BuildPlainTextAlternative(string html)
    {
        var withoutHead = HeadRx.Replace(html, string.Empty);
        var withoutComments = CommentRx.Replace(withoutHead, string.Empty);
        var withBreaks = BlockBreakRx.Replace(withoutComments, "\n");
        var withoutTags = TagRx.Replace(withBreaks, string.Empty);
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return BlankRunRx.Replace(decoded, "\n\n").Trim();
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
            "trial_generic" => BuildTrialTemplate(
                data,
                "Your trial update",
                "Here's an update on your SCRIPE trial. Check your trial status and remaining time below.",
                EmailTone.Brand
            ),
            "MagicLinkLogin" => BuildMagicLinkTemplate(data),
            "PasswordResetMagicLink" => BuildPasswordResetMagicLinkTemplate(data),
            "WelcomeSelfService" => BuildWelcomeSelfServiceTemplate(data),
            "SignupCheckoutCreated" => BuildSignupCheckoutCreatedTemplate(data),
            "SignupCheckoutCompleted" => BuildSignupCheckoutCompletedTemplate(data),
            "SignupContactSales" => BuildSignupContactSalesTemplate(data),
            "PasswordChanged" => BuildPasswordChangedTemplate(data),
            "SecurityAlert" => BuildSecurityAlertTemplate(data),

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

    private (string Subject, string Body) BuildWelcomeSelfServiceTemplate(IDictionary<string, string> data)
    {
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Workspace";
        var adminName = data.TryGetValue("AdminName", out var an) ? an : "there";
        var subdomain = data.TryGetValue("Subdomain", out var sd) ? sd : "";
        var loginUrl = data.TryGetValue("LoginUrl", out var lu) ? lu : "#";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Free";

        return (
            $"Your {tenantName} workspace is live! 🎉",
            Page(
                $"Welcome to SCRIPE! 🎉",
                "Your workspace is live — let's get started",
                P($"Hi {Strong(adminName)},")
                    + P($"Your workspace {Em(tenantName)} is ready. You're on the {Em(editionName)} plan — no credit card required.")
                    + Card(
                        Rows(
                            Row("Workspace", tenantName),
                            Row("Subdomain", subdomain),
                            Row("Plan", editionName)
                        ),
                        "Workspace Details"
                    )
                    + Button(loginUrl, "Go to My Workspace →", EmailTone.Brand)
                    + LinkFallback(loginUrl)
                    + Steps(
                        ("Sign in", "Use your email and password to log in."),
                        ("Explore", "Tour the dashboard and discover what SCRIPE can do."),
                        ("Invite your team", "Add teammates from the Admin panel.")
                    )
                    + Muted("Need help? Reply to this email or visit our support centre."),
                _logoUrl,
                preheader: $"Your SCRIPE workspace '{tenantName}' is live — log in now."
            )
        );
    }

    private (string Subject, string Body) BuildSignupCheckoutCreatedTemplate(IDictionary<string, string> data)
    {
        var adminName = data.TryGetValue("AdminName", out var an) ? an : "there";
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Workspace";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Subscription";
        var checkoutUrl = data.TryGetValue("CheckoutUrl", out var cu) ? cu : "#";
        var billingCycle = data.TryGetValue("BillingCycle", out var bc) ? bc : "Monthly";
        var amount = data.TryGetValue("Amount", out var am) ? am : "—";
        var currency = data.TryGetValue("Currency", out var cr) ? cr : "USD";

        return (
            $"Complete your {editionName} subscription — SCRIPE",
            Page(
                "You're almost there! 💳",
                "One step away from your workspace",
                P($"Hi {Strong(adminName)},")
                    + P($"Your workspace {Em(tenantName)} has been created. Complete the payment below to activate your {Em(editionName)} subscription:")
                    + Card(
                        Rows(
                            Row("Workspace", tenantName),
                            Row("Plan", editionName),
                            Row("Billing", billingCycle),
                            Row("Amount", $"{amount} {currency}", highlight: true)
                        ),
                        "Order Summary"
                    )
                    + Button(checkoutUrl, "Complete Payment →", EmailTone.Brand)
                    + LinkFallback(checkoutUrl)
                    + Callout("⏳ Your checkout link is valid for 24 hours. If it expires, you can return to the signup page to generate a new one.", EmailTone.Warning)
                    + Muted("Questions about your order? Contact our sales team."),
                _logoUrl,
                preheader: $"Complete your {editionName} payment to activate your SCRIPE workspace."
            )
        );
    }

    private (string Subject, string Body) BuildSignupCheckoutCompletedTemplate(IDictionary<string, string> data)
    {
        var adminName = data.TryGetValue("AdminName", out var an) ? an : "there";
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Workspace";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Subscription";
        var loginUrl = data.TryGetValue("LoginUrl", out var lu) ? lu : "#";
        var subdomain = data.TryGetValue("Subdomain", out var sd) ? sd : "";

        return (
            $"Payment confirmed — your {tenantName} workspace is live! 🎉",
            Page(
                "You're in! Your workspace is live 🚀",
                "Payment confirmed — everything is ready",
                P($"Hi {Strong(adminName)},")
                    + P($"Great news! Your payment was confirmed and your {Em(editionName)} workspace {Em(tenantName)} is now fully active.")
                    + Card(
                        Rows(
                            Row("Workspace", tenantName),
                            Row("Subdomain", subdomain),
                            Row("Plan", editionName, highlight: true)
                        ),
                        "Workspace Summary"
                    )
                    + Button(loginUrl, "Go to My Workspace →", EmailTone.Success)
                    + LinkFallback(loginUrl)
                    + Steps(
                        ("Sign in", "Use the credentials you created during signup."),
                        ("Configure", "Set up your workspace profile and branding."),
                        ("Invite", "Add your team members from the Admin panel.")
                    )
                    + Muted("A payment receipt will be emailed separately. Need help? We're here."),
                _logoUrl,
                preheader: $"Payment confirmed — your SCRIPE workspace '{tenantName}' is live."
            )
        );
    }

    private (string Subject, string Body) BuildSignupContactSalesTemplate(IDictionary<string, string> data)
    {
        var adminName = data.TryGetValue("AdminName", out var an) ? an : "there";
        var tenantName = data.TryGetValue("TenantName", out var tn) ? tn : "Your Organization";
        var editionName = data.TryGetValue("EditionName", out var en) ? en : "Enterprise";
        var email = data.TryGetValue("Email", out var em) ? em : "";

        return (
            $"We received your {editionName} request — SCRIPE",
            Page(
                "We'll be in touch soon! 📬",
                "Our sales team has your request",
                P($"Hi {Strong(adminName)},")
                    + P($"Thanks for your interest in {Em(editionName)} for {Em(tenantName)}. Our sales team will reach out to {Em(email)} within 1–2 business days to discuss your requirements.")
                    + Card(
                        Rows(
                            Row("Organization", tenantName),
                            Row("Plan Requested", editionName),
                            Row("Contact Email", email)
                        ),
                        "Request Summary"
                    )
                    + Callout("While you wait, your workspace has been created and will be activated once your plan is confirmed. You can check your signup status at any time.", EmailTone.Info)
                    + Muted("Didn't submit this request? Please contact us immediately so we can verify your account."),
                _logoUrl,
                preheader: $"We received your {editionName} request for {tenantName} — we'll be in touch soon."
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

    private (string Subject, string Body) BuildPasswordChangedTemplate(IDictionary<string, string> data)
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";

        return (
            "Your password was changed — SCRIPE",
            Page(
                "Your password was changed",
                "A confirmation for your records",
                P($"Hi {Strong(userName)},")
                    + P("This confirms that your SCRIPE account password was just changed.")
                    + Callout(
                        "If this wasn't you, contact support immediately — your account may be compromised.",
                        EmailTone.Danger
                    )
                    + Muted("Sent by SCRIPE Security. This is a security notification, not a promotional message."),
                _logoUrl,
                preheader: "Your SCRIPE account password was just changed."
            )
        );
    }

    private (string Subject, string Body) BuildSecurityAlertTemplate(IDictionary<string, string> data)
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var alertReason = data.TryGetValue("AlertReason", out var reason)
            ? reason
            : "We noticed unusual activity on your account.";

        return (
            "Security alert — SCRIPE",
            Page(
                "Security alert",
                "Something you should know about your account",
                P($"Hi {Strong(userName)},")
                    + P(Strong(H(alertReason)))
                    + Callout(
                        "If you don't recognize this activity, contact support immediately and reset your password.",
                        EmailTone.Warning
                    )
                    + Muted("Sent by SCRIPE Security. Never share your password or verification codes with anyone."),
                _logoUrl,
                preheader: "A security notification about your SCRIPE account."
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
