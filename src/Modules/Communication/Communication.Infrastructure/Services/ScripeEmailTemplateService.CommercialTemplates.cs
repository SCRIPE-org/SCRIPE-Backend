using Core.Application.Emails;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Commercial, billing, trial, and self-service signup template builders for <see cref="ScripeEmailTemplateService"/>.
/// </summary>
public sealed partial class ScripeEmailTemplateService
{
    private static (string Subject, string Body) BuildPaymentLinkTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var tenantName = GetOrDefault(data, "TenantName", "Your Organization");
        var editionName = GetOrDefault(data, "EditionName", "Subscription");
        var safePaymentUrl = SafeUrl(data, "PaymentUrl");
        var amount = GetOrDefault(data, "Amount", "—");
        var currency = GetOrDefault(data, "Currency", "USD");
        var billingCycle = GetOrDefault(data, "BillingCycle", "Monthly");

        var qrBlock = string.Empty;
        if (
            data.TryGetValue("QrCodeDataUri", out var qrUri)
            && EmailSecurityPolicies.IsSafePngDataUri(qrUri)
        )
        {
            qrBlock = Card(
                $"""<div align="center" style="text-align:center;"><img src="{H(qrUri.Trim())}" width="160" height="160" alt="" border="0" style="display:block;margin:0 auto;border:0;" /></div>""",
                "Scan QR to Pay"
            );
        }

        return (
            $"Complete your payment — {editionName}",
            Page(
                "One step from launch 💳",
                "Complete your payment to activate your subscription",
                P(
                    $"Hi,<br/>A subscription to {Em(H(editionName))} has been set up for {Strong(H(tenantName))}. Complete the payment below to activate your plan:"
                )
                    + Card(
                        Rows(
                            Row("Plan", H(editionName)),
                            Row("Billing Cycle", H(billingCycle)),
                            Row(
                                "Amount",
                                $"{H(amount)} {H(currency)}",
                                highlight: true,
                                isLast: true
                            )
                        ),
                        "Order Summary"
                    )
                    + qrBlock
                    + Button(safePaymentUrl, "Complete Payment →")
                    + LinkFallback(safePaymentUrl)
                    + Muted("If you didn't expect this email, please contact your administrator."),
                logoUrl,
                preheader: $"Complete your {H(editionName)} payment to activate your plan."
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
        var editionName = GetOrDefault(data, "EditionName", "Trial Plan");
        var daysRemaining = GetOrDefault(data, "DaysRemaining", "—");
        var trialEndDate = GetOrDefault(data, "TrialEndDate", "soon", "TrialEndsOn");

        return (
            headline,
            Page(
                H(headline),
                "Your SCRIPE trial status",
                P(H(message))
                    + Card(
                        Rows(
                            Row("Plan", H(editionName)),
                            Row("Days Remaining", H(daysRemaining), highlight: true),
                            Row("Trial Ends", H(trialEndDate), isLast: true)
                        ),
                        "Trial Summary"
                    )
                    + Callout(
                        "💡 Upgrading keeps everything exactly as you've set it up — your data, your team, your configuration.",
                        tone
                    )
                    + Muted("Contact your administrator to upgrade your plan."),
                logoUrl,
                preheader: $"{H(editionName)}: {H(daysRemaining)} day(s) remaining in your trial."
            )
        );
    }

    private static (string Subject, string Body) BuildWelcomeSelfServiceTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var tenantName = GetOrDefault(data, "TenantName", "Your Workspace");
        var adminName = GetOrDefault(data, "AdminName", "there", "UserName");
        var subdomain = GetOrDefault(data, "Subdomain", "—");
        var safeLoginUrl = SafeUrl(data, "LoginUrl");
        var editionName = GetOrDefault(data, "EditionName", "Free");

        return (
            $"Your {tenantName} workspace is live! 🎉",
            Page(
                "Welcome to SCRIPE! 🎉",
                "Your workspace is live — let's get started",
                P($"Hi {Strong(H(adminName))},")
                    + P(
                        $"Your workspace {Em(H(tenantName))} is ready. You're on the {Em(H(editionName))} plan — no credit card required."
                    )
                    + Card(
                        Rows(
                            Row("Workspace", H(tenantName)),
                            Row("Subdomain", H(subdomain)),
                            Row("Plan", H(editionName), isLast: true)
                        ),
                        "Workspace Details"
                    )
                    + Button(safeLoginUrl, "Go to My Workspace →", EmailTone.Brand)
                    + LinkFallback(safeLoginUrl)
                    + Steps(
                        ("Sign in", "Use your email and password to log in."),
                        ("Explore", "Tour the dashboard and discover what SCRIPE can do."),
                        ("Invite your team", "Add teammates from the Admin panel.")
                    )
                    + Muted("Need help? Reply to this email or visit our support centre."),
                logoUrl,
                preheader: $"Your SCRIPE workspace '{H(tenantName)}' is live — log in now."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupCheckoutCreatedTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var adminName = GetOrDefault(data, "AdminName", "there", "UserName");
        var tenantName = GetOrDefault(data, "TenantName", "Your Workspace");
        var editionName = GetOrDefault(data, "EditionName", "Subscription");
        var safeCheckoutUrl = SafeUrl(data, "CheckoutUrl", "PaymentUrl");
        var billingCycle = GetOrDefault(data, "BillingCycle", "Monthly");
        var amount = GetOrDefault(data, "Amount", "—");
        var currency = GetOrDefault(data, "Currency", "USD");

        return (
            $"Complete your {editionName} subscription — SCRIPE",
            Page(
                "You're almost there! 💳",
                "One step away from your workspace",
                P($"Hi {Strong(H(adminName))},")
                    + P(
                        $"Your workspace {Em(H(tenantName))} has been created. Complete the payment below to activate your {Em(H(editionName))} subscription:"
                    )
                    + Card(
                        Rows(
                            Row("Workspace", H(tenantName)),
                            Row("Plan", H(editionName)),
                            Row("Billing", H(billingCycle)),
                            Row(
                                "Amount",
                                $"{H(amount)} {H(currency)}",
                                highlight: true,
                                isLast: true
                            )
                        ),
                        "Order Summary"
                    )
                    + Button(safeCheckoutUrl, "Complete Payment →", EmailTone.Brand)
                    + LinkFallback(safeCheckoutUrl)
                    + Callout(
                        "⏳ Your checkout link is valid for 24 hours. If it expires, you can return to the signup page to generate a new one.",
                        EmailTone.Warning
                    )
                    + Muted("Questions about your order? Contact our sales team."),
                logoUrl,
                preheader: $"Complete your {H(editionName)} payment to activate your SCRIPE workspace."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupCheckoutCompletedTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var adminName = GetOrDefault(data, "AdminName", "there", "UserName");
        var tenantName = GetOrDefault(data, "TenantName", "Your Workspace");
        var editionName = GetOrDefault(data, "EditionName", "Subscription");
        var subdomain = GetOrDefault(data, "Subdomain", "—");
        var safeLoginUrl = SafeUrl(data, "LoginUrl");
        var rawFinalizeUrl = GetOrDefault(data, "FinalizeUrl", string.Empty);
        var safeFinalizeUrl = !string.IsNullOrEmpty(rawFinalizeUrl)
            ? H(EmailSecurityPolicies.SafeHttpUrl(rawFinalizeUrl))
            : string.Empty;
        var hasFinalizeUrl = !string.IsNullOrEmpty(safeFinalizeUrl) && safeFinalizeUrl != "#";
        var trialEndsOn = GetOrDefault(data, "TrialEndsOn", string.Empty);

        var summaryRows = new List<string>
        {
            Row("Workspace", H(tenantName)),
            Row("Subdomain", H(subdomain)),
            Row("Plan", H(editionName), highlight: true, isLast: string.IsNullOrEmpty(trialEndsOn)),
        };
        if (!string.IsNullOrEmpty(trialEndsOn))
        {
            summaryRows.Add(Row("Trial Ends", H(trialEndsOn), isLast: true));
        }

        var primaryUrl = hasFinalizeUrl ? safeFinalizeUrl : safeLoginUrl;
        var primaryLabel = hasFinalizeUrl ? "Complete Workspace Setup →" : "Go to My Workspace →";

        return (
            $"Payment confirmed — your {tenantName} workspace is live! 🎉",
            Page(
                "You're in! Your workspace is live 🚀",
                "Payment confirmed — everything is ready",
                P($"Hi {Strong(H(adminName))},")
                    + P(
                        $"Great news! Your payment was confirmed and your {Em(H(editionName))} workspace {Em(H(tenantName))} is now fully active."
                    )
                    + Card(Rows([.. summaryRows]), "Workspace Summary")
                    + Button(primaryUrl, primaryLabel, EmailTone.Success)
                    + LinkFallback(primaryUrl)
                    + Steps(
                        ("Sign in", "Use the credentials you created during signup."),
                        ("Configure", "Set up your workspace profile and branding."),
                        ("Invite", "Add your team members from the Admin panel.")
                    )
                    + Muted("A payment receipt will be emailed separately. Need help? We're here."),
                logoUrl,
                preheader: $"Payment confirmed — your SCRIPE workspace '{H(tenantName)}' is live."
            )
        );
    }

    private static (string Subject, string Body) BuildSignupContactSalesTemplate(
        IDictionary<string, string> data,
        string? logoUrl
    )
    {
        var adminName = GetOrDefault(data, "AdminName", "there", "UserName");
        var tenantName = GetOrDefault(data, "TenantName", "Your Organization");
        var editionName = GetOrDefault(data, "EditionName", "Enterprise");
        var email = GetOrDefault(data, "Email", "—");

        return (
            $"We received your {editionName} request — SCRIPE",
            Page(
                "We'll be in touch soon! 📬",
                "Our sales team has your request",
                P($"Hi {Strong(H(adminName))},")
                    + P(
                        $"Thanks for your interest in {Em(H(editionName))} for {Em(H(tenantName))}. Our sales team will reach out to {Em(H(email))} within 1–2 business days to discuss your requirements."
                    )
                    + Card(
                        Rows(
                            Row("Organization", H(tenantName)),
                            Row("Plan Requested", H(editionName)),
                            Row("Contact Email", H(email), isLast: true)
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
                preheader: $"We received your {H(editionName)} request for {H(tenantName)} — we'll be in touch soon."
            )
        );
    }
}
