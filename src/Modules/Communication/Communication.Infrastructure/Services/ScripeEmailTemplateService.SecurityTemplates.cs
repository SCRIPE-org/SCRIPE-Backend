using Core.Application.Emails;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Authentication, OTP, magic-link, password-reset, security-alert, and account-setup template builders
/// for <see cref="ScripeEmailTemplateService"/>.
/// </summary>
public sealed partial class ScripeEmailTemplateService
{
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
            H(title),
            H(tagline),
            P($"Hi {Strong(H(userName))},")
                + P(H(intro))
                + CodeBox(H(code))
                + Callout(expiryNote)
                + Muted(
                    "Sent by SCRIPE Security. Never share this code — our team will never ask for it."
                ),
            logoUrl,
            preheader: H(preheader)
        );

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
            H(title),
            H(tagline),
            P($"مرحبًا {Strong(H(userName))}،", rtl: true)
                + P(H(intro), rtl: true)
                + CodeBox(H(code), rtl: true)
                + Callout(expiryNote, rtl: true)
                + Muted(
                    "أُرسلت بواسطة أمان SCRIPE. لا تشارك هذا الرمز أبدًا — لن يطلبه فريقنا منك مطلقًا.",
                    rtl: true
                ),
            logoUrl,
            rtl: true,
            preheader: H(preheader)
        );

    private static (string Subject, string Body) BuildMagicLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = GetOrDefault(data, "UserName", "User", "Username");
        var safeMagicLinkUrl = SafeUrl(data, "MagicLinkUrl");
        var expiryMinutes = ResolveExpiryMinutes(data);
        var workspaceCount = GetOrDefault(data, "WorkspaceCount", "1");

        var workspaceText =
            int.TryParse(workspaceCount, out var wc) && wc > 1
                ? $"access your {wc} workspaces"
                : "sign in to your workspace";

        return (
            "Your magic sign-in link ✨ — SCRIPE",
            Page(
                "Sign in with a tap ✨",
                "Instant passwordless authentication",
                P($"Hi {Strong(H(userName))},")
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

    private static (string Subject, string Body) BuildPasswordResetMagicLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var userName = GetOrDefault(data, "UserName", "User", "Username");
        var safeResetLink = SafeUrl(data, "ResetLink", "ResetUrl");
        var expiryMinutes = ResolveExpiryMinutes(data);

        if (IsArabic(data))
        {
            return (
                "إعادة تعيين كلمة المرور — SCRIPE",
                Page(
                    "إعادة تعيين كلمة المرور",
                    "رابط آمن لإعادة التعيين بنقرة واحدة",
                    P($"مرحبًا {Strong(H(userName))}،", rtl: true)
                        + P(
                            "تلقينا طلبًا لإعادة تعيين كلمة مرور حسابك في SCRIPE. اضغط على الزر أدناه لاختيار كلمة مرور جديدة:",
                            rtl: true
                        )
                        + Button(safeResetLink, "إعادة تعيين كلمة المرور", rtl: true)
                        + LinkFallback(safeResetLink, rtl: true)
                        + Callout(
                            $"⏳ تنتهي صلاحية هذا الرابط خلال <strong>{H(expiryMinutes)} دقيقة</strong> ويمكن استخدامه مرة واحدة فقط.",
                            rtl: true
                        )
                        + Muted(
                            "لم تطلب إعادة التعيين؟ يمكنك تجاهل هذه الرسالة بأمان — لن تتغير كلمة المرور.",
                            rtl: true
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
                P($"Hi {Strong(H(userName))},")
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
        var userName = GetOrDefault(data, "UserName", "User", "Username");
        if (IsArabic(data))
        {
            return (
                "تم تغيير كلمة المرور — SCRIPE",
                Page(
                    "تم تغيير كلمة المرور",
                    "تأكيد لسجلاتك الأمنية",
                    P($"مرحبًا {Strong(H(userName))}،", rtl: true)
                        + P(
                            "يؤكد هذا البريد أنه تم تغيير كلمة مرور حسابك في SCRIPE للتو.",
                            rtl: true
                        )
                        + Callout(
                            "إذا لم تكن أنت من قام بهذا التغيير، تواصل مع الدعم فورًا — قد يكون حسابك معرضًا للخطر.",
                            EmailTone.Danger,
                            rtl: true
                        )
                        + Muted(
                            "أُرسلت بواسطة أمان SCRIPE. هذا إشعار أمني وليس رسالة ترويجية.",
                            rtl: true
                        ),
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
                P($"Hi {Strong(H(userName))},")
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
        var userName = GetOrDefault(data, "UserName", "User", "Username");
        var alertReason = GetOrDefault(
            data,
            "AlertReason",
            "We noticed unusual activity on your account."
        );

        return (
            "Security alert — SCRIPE",
            Page(
                "Security alert",
                "Something you should know about your account",
                P($"Hi {Strong(H(userName))},")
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
        var tenantName = GetOrDefault(data, "TenantName", "Your Organization");
        var username = GetOrDefault(data, "Username", "admin", "UserName");
        var safeSetupUrl = SafeUrl(data, "SetupUrl");
        var expiryHours = GetOrDefault(data, "ExpiryHours", "24");

        return (
            $"Set up your account — {tenantName}",
            Page(
                $"Welcome to {H(tenantName)} 🚀",
                "Your administrator account is ready to be activated",
                P($"Hi {Strong(H(username))},")
                    + P(
                        "An administrator account has been created for you. Click the button below to set your password and activate your account:"
                    )
                    + Button(safeSetupUrl, "Activate My Account →")
                    + LinkFallback(safeSetupUrl)
                    + Callout(
                        $"⏳ This link expires in <strong>{H(expiryHours)} hours</strong>. If it expires, your administrator can resend the invitation."
                    )
                    + Muted("If you didn't expect this email, you can safely ignore it."),
                logoUrl,
                preheader: $"Activate your {H(tenantName)} administrator account."
            )
        );
    }
}
