using System.Net;
using System.Text.RegularExpressions;
using Core.Application.Emails;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Thread-safe singleton/scoped service that renders SCRIPE's transactional email templates
/// with full dark/light adaptive styling, RTL support, and plain-text alternatives.
/// </summary>
public sealed partial class ScripeEmailTemplateService : IScripeEmailTemplateService
{
    private static readonly Regex HeadRx = MyRegex();
    private static readonly Regex CommentRx = MyRegex1();
    private static readonly Regex BlockBreakRx = MyRegex2();
    private static readonly Regex TagRx = MyRegex3();
    private static readonly Regex BlankRunRx = MyRegex4();

    public string BuildPlainTextAlternative(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var withoutHead = HeadRx.Replace(html, string.Empty);
        var withoutComments = CommentRx.Replace(withoutHead, string.Empty);
        var withBreaks = BlockBreakRx.Replace(withoutComments, "\n");
        var withoutTags = TagRx.Replace(withBreaks, string.Empty);
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return BlankRunRx.Replace(decoded, "\n\n").Trim();
    }

    /// <summary>
    /// Renders a named transactional email template, sanitizing the resulting subject line against CR/LF injection.
    /// </summary>
    /// <param name="templateName">Template identifier.</param>
    /// <param name="templateData">Key-value substitution data for the template.</param>
    /// <param name="logoUrl">Optional platform or tenant logo URL.</param>
    /// <returns>A tuple containing the sanitized subject, rendered HTML body, and plain-text alternative.</returns>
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
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var code = data.TryGetValue("Code", out var c) ? c : "";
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
                    P($"You have a new notification from SCRIPE. Reference: {Strong(code)}"),
                    logoUrl
                )
            ),
        };
    }

    private static string BuildCodeEmail(
        string title,
        string tagline,
        string userName,
        string intro,
        string code,
        string expiryNote,
        string preheader,
        string? logoUrl
    ) =>
        Page(
            title,
            tagline,
            P($"Hi {Strong(userName)},")
                + P(intro)
                + CodeBox(code)
                + Callout(expiryNote)
                + Muted(
                    "Sent by SCRIPE Security. Never share this code — our team will never ask for it."
                ),
            logoUrl,
            preheader: preheader
        );

    private static (string Subject, string Body) BuildMagicLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var magicLinkUrl = data.TryGetValue("MagicLinkUrl", out var url) ? url : "#";
        var safeMagicLinkUrl = H(magicLinkUrl);
        var expiryMinutes = ResolveExpiryMinutes(data);
        var workspaceCount = data.TryGetValue("WorkspaceCount", out var count) ? count : "1";

        var workspaceText =
            int.TryParse(workspaceCount, out var wc) && wc > 1
                ? $"access your {wc} workspaces"
                : "sign in to your workspace";

        return (
            "Your magic sign-in link ✨ — SCRIPE",
            Page(
                "Sign in with a tap ✨",
                "Instant passwordless authentication",
                P($"Hi {Strong(userName)},")
                    + P(
                        $"We received a request to sign in to SCRIPE with a magic link. Click the button below to {workspaceText} instantly — no password needed."
                    )
                    + Button(safeMagicLinkUrl, "Sign In Instantly")
                    + LinkFallback(safeMagicLinkUrl)
                    + Callout(
                        $"⏳ This link expires in <strong>{H(expiryMinutes)} minutes</strong> and can only be used once."
                    )
                    + Muted(
                        "Didn't request this link? You can safely ignore this email — no one can sign in without it."
                    ),
                logoUrl,
                preheader: "Your one-tap sign-in link is inside."
            )
        );
    }

    private static (string Subject, string Body) BuildPaymentLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                P(
                    $"Hi,<br/>A subscription to {Em(editionName)} has been set up for {Strong(tenantName)}. Complete the payment below to activate your plan:"
                )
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
                logoUrl,
                preheader: $"Complete your {editionName} payment to activate your plan."
            )
        );
    }

    private static (string Subject, string Body) BuildTrialTemplate(
        IDictionary<string, string> data,
        string headline,
        string message,
        EmailTone tone,
        string? logoUrl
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
                logoUrl,
                preheader: $"{editionName}: {daysRemaining} day(s) remaining in your trial."
            )
        );
    }

    private static (string Subject, string Body) BuildWelcomeSelfServiceTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                    + P(
                        $"Your workspace {Em(tenantName)} is ready. You're on the {Em(editionName)} plan — no credit card required."
                    )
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
                logoUrl,
                preheader: $"Your SCRIPE workspace '{tenantName}' is live — log in now."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupCheckoutCreatedTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                    + P(
                        $"Your workspace {Em(tenantName)} has been created. Complete the payment below to activate your {Em(editionName)} subscription:"
                    )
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
                    + Callout(
                        "⏳ Your checkout link is valid for 24 hours. If it expires, you can return to the signup page to generate a new one.",
                        EmailTone.Warning
                    )
                    + Muted("Questions about your order? Contact our sales team."),
                logoUrl,
                preheader: $"Complete your {editionName} payment to activate your SCRIPE workspace."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupCheckoutCompletedTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                    + P(
                        $"Great news! Your payment was confirmed and your {Em(editionName)} workspace {Em(tenantName)} is now fully active."
                    )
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
                logoUrl,
                preheader: $"Payment confirmed — your SCRIPE workspace '{tenantName}' is live."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupContactSalesTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                    + P(
                        $"Thanks for your interest in {Em(editionName)} for {Em(tenantName)}. Our sales team will reach out to {Em(email)} within 1–2 business days to discuss your requirements."
                    )
                    + Card(
                        Rows(
                            Row("Organization", tenantName),
                            Row("Plan Requested", editionName),
                            Row("Contact Email", email)
                        ),
                        "Request Summary"
                    )
                    + Callout(
                        "While you wait, your workspace has been created and will be activated once your plan is confirmed. You can check your signup status at any time.",
                        EmailTone.Info
                    )
                    + Muted(
                        "Didn't submit this request? Please contact us immediately so we can verify your account."
                    ),
                logoUrl,
                preheader: $"We received your {editionName} request for {tenantName} — we'll be in touch soon."
            )
        );
    }

    private static string ResolveExpiryMinutes(IDictionary<string, string> data)
    {
        if (data.TryGetValue("ExpiresInMinutes", out var exp) && !string.IsNullOrWhiteSpace(exp))
            return exp.Trim();
        if (data.TryGetValue("ExpiryMinutes", out var expAlt) && !string.IsNullOrWhiteSpace(expAlt))
            return expAlt.Trim();
        return "10";
    }

    private static bool IsArabic(IDictionary<string, string> data) =>
        data.TryGetValue("Language", out var lang)
        && lang.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

    private static string BuildCodeEmailAr(
        string title,
        string tagline,
        string userName,
        string intro,
        string code,
        string expiryNote,
        string preheader,
        string? logoUrl
    ) =>
        Page(
            title,
            tagline,
            P($"مرحبًا {Strong(userName)}،", rtl: true)
                + P(intro, rtl: true)
                + CodeBox(code)
                + Callout(expiryNote, rtl: true)
                + Muted(
                    "أُرسلت بواسطة أمان SCRIPE. لا تشارك هذا الرمز أبدًا — لن يطلبه فريقنا منك مطلقًا."
                ),
            logoUrl,
            rtl: true,
            preheader: preheader
        );

    private static (string Subject, string Body) BuildPasswordResetMagicLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        var resetLink = data.TryGetValue("ResetLink", out var rl)
            ? rl
            : (data.TryGetValue("ResetUrl", out var ru) ? ru : "#");
        var safeResetLink = H(resetLink);
        var expiryMinutes = ResolveExpiryMinutes(data);

        if (IsArabic(data))
        {
            return (
                "إعادة تعيين كلمة المرور — SCRIPE",
                Page(
                    "إعادة تعيين كلمة المرور",
                    "رابط آمن لإعادة التعيين بنقرة واحدة",
                    P($"مرحبًا {Strong(userName)}،", rtl: true)
                        + P(
                            "تلقينا طلبًا لإعادة تعيين كلمة مرور حسابك في SCRIPE. اضغط على الزر أدناه لاختيار كلمة مرور جديدة:",
                            rtl: true
                        )
                        + Button(safeResetLink, "إعادة تعيين كلمة المرور")
                        + LinkFallback(safeResetLink)
                        + Callout(
                            $"⏳ تنتهي صلاحية هذا الرابط خلال <strong>{H(expiryMinutes)} دقيقة</strong> ويمكن استخدامه مرة واحدة فقط.",
                            rtl: true
                        )
                        + Muted(
                            "لم تطلب إعادة التعيين؟ يمكنك تجاهل هذه الرسالة بأمان — لن تتغير كلمة المرور."
                        ),
                    logoUrl,
                    rtl: true,
                    preheader: "رابط إعادة تعيين كلمة المرور الآمن بالداخل."
                )
            );
        }

        return (
            "Reset your password — SCRIPE",
            Page(
                "Reset your password",
                "A secure one-click reset link",
                P($"Hi {Strong(userName)},")
                    + P(
                        "We received a request to reset your SCRIPE password. Click the button below to choose a new one:"
                    )
                    + Button(safeResetLink, "Reset My Password")
                    + LinkFallback(safeResetLink)
                    + Callout(
                        $"⏳ This link expires in <strong>{H(expiryMinutes)} minutes</strong> and can only be used once."
                    )
                    + Muted(
                        "Didn't request a reset? You can safely ignore this email — your password will not change."
                    ),
                logoUrl,
                preheader: "Your secure password reset link is inside."
            )
        );
    }

    private static (string Subject, string Body) BuildPasswordChangedTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = data.TryGetValue("UserName", out var name) ? name : "User";
        if (IsArabic(data))
        {
            return (
                "تم تغيير كلمة المرور — SCRIPE",
                Page(
                    "تم تغيير كلمة المرور",
                    "تأكيد لسجلاتك الأمنية",
                    P($"مرحبًا {Strong(userName)}،", rtl: true)
                        + P("يؤكد هذا البريد أنه تم تغيير كلمة مرور حسابك في SCRIPE للتو.", rtl: true)
                        + Callout(
                            "إذا لم تكن أنت من قام بهذا التغيير، تواصل مع الدعم فورًا — قد يكون حسابك معرضًا للخطر.",
                            EmailTone.Danger,
                            rtl: true
                        )
                        + Muted("أُرسلت بواسطة أمان SCRIPE. هذا إشعار أمني وليس رسالة ترويجية."),
                    logoUrl,
                    rtl: true,
                    preheader: "تم تغيير كلمة مرور حسابك في SCRIPE."
                )
            );
        }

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
                    + Muted(
                        "Sent by SCRIPE Security. This is a security notification, not a promotional message."
                    ),
                logoUrl,
                preheader: "Your SCRIPE account password was just changed."
            )
        );
    }

    private static (string Subject, string Body) BuildSecurityAlertTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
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
                    + Muted(
                        "Sent by SCRIPE Security. Never share your password or verification codes with anyone."
                    ),
                logoUrl,
                preheader: "A security notification about your SCRIPE account."
            )
        );
    }

    private static (string Subject, string Body) BuildAccountSetupTemplate(
        IDictionary<string, string> data,
        string? logoUrl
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
                    + P(
                        "An administrator account has been created for you. Click the button below to set your password and activate your account:"
                    )
                    + Button(setupUrl, "Activate My Account →")
                    + LinkFallback(setupUrl)
                    + Callout(
                        $"⏳ This link expires in <strong>{expiryHours} hours</strong>. If it expires, your administrator can resend the invitation."
                    )
                    + Muted("If you didn't expect this email, you can safely ignore it."),
                logoUrl,
                preheader: $"Activate your {tenantName} administrator account."
            )
        );
    }

    [GeneratedRegex(
        "<head[\\s\\S]*?</head>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex("<!--[\\s\\S]*?-->", RegexOptions.Compiled)]
    private static partial Regex MyRegex1();

    [GeneratedRegex(
        "</(p|div|tr|table|h1|h2|h3|li)>|<br\\s*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex2();

    [GeneratedRegex("<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex MyRegex3();

    [GeneratedRegex(@"[ \t]*\n[ \t]*(\n[ \t]*)+", RegexOptions.Compiled)]
    private static partial Regex MyRegex4();
}
