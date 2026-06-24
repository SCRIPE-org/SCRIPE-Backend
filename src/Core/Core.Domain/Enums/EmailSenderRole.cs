namespace Core.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Email Sender Role component within the identity, billing, or system layers.
/// </summary>
public enum EmailSenderRole
{
    /// <summary>
    /// Default sender. Used when no specific role is required.
    /// Maps to the primary <c>Email:FromEmail</c> config (support@scripe.org).
    /// </summary>
    Default = 0,

    /// <summary>
    /// Authentication emails: OTP codes, magic links, password resets,
    /// email verification, passkey prompts, account lockout alerts.
    /// Alias: noreply@scripe.org
    /// </summary>
    Auth = 1,

    /// <summary>
    /// Sales outreach emails: contact-sales confirmations, sales-team
    /// lead alerts, payment links, upgrade prompts, proposal emails.
    /// Alias: sales@scripe.org
    /// </summary>
    Sales = 2,

    /// <summary>
    /// Operations / platform alerts: ops notifications, system health
    /// alerts, lead daily-cap warnings, background job failures.
    /// Alias: ops@scripe.org
    /// </summary>
    Ops = 3,

    /// <summary>
    /// Billing and financial emails: payment confirmations, invoices,
    /// dunning notices, subscription changes, trial notifications.
    /// Alias: billing@scripe.org
    /// </summary>
    Billing = 4,

    /// <summary>
    /// Marketing and product emails: trial welcome, re-engagement,
    /// feature announcements, newsletters.
    /// Alias: hello@scripe.org
    /// </summary>
    Marketing = 5,

    /// <summary>
    /// Support and onboarding replies: account setup, helpdesk tickets,
    /// general "reply-to-us" emails.
    /// Alias: support@scripe.org
    /// </summary>
    Support = 6,

    /// <summary>
    /// Security notifications, responsible disclosure, and vulnerability reports.
    /// Alias: security@scripe.org
    /// </summary>
    Security = 7,

    /// <summary>
    /// Privacy inquiries, data access, erasure/DSR, and GDPR/CCPA requests.
    /// Alias: privacy@scripe.org
    /// </summary>
    Privacy = 8,

    /// <summary>
    /// Regulatory compliance, audits, certifications, and enterprise assurance.
    /// Alias: compliance@scripe.org
    /// </summary>
    Compliance = 9,
}
