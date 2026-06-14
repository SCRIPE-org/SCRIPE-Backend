using System.ComponentModel.DataAnnotations;

namespace Identity.Infrastructure.Settings;

/// <summary>
/// Per-role sender alias profile.
/// Configures the From: address/name for a specific <see cref="Core.Application.Abstractions.EmailSenderRole"/>.
/// SMTP authentication (User/Pass) is always performed with the primary account.
/// Google Workspace "Send As" aliases make this work without additional passwords.
/// </summary>
public sealed class EmailSenderProfile
{
    /// <summary>Overrides the From: email address for this role alias.</summary>
    [EmailAddress]
    public string? FromEmail { get; set; }

    /// <summary>Overrides the From: display name for this role alias.</summary>
    public string? FromName { get; set; }
}

/// <summary>
/// Email service configuration settings.
///
/// Enterprise-scale named sender architecture:
/// A single SMTP credential (Email:User / Email:Pass) authenticates with
/// Google Workspace. Each <see cref="Core.Application.Abstractions.EmailSenderRole"/>
/// maps to a Google Workspace group alias via Email:Senders:{Role}.
/// The SMTP server sends on behalf of each alias without extra passwords.
///
/// Role → Alias mapping (default):
///   Auth     → noreply@scripe.org       (OTPs, magic links, verifications)
///   Sales    → sales@scripe.org         (contact-sales, lead alerts, proposals)
///   Ops      → ops@scripe.org           (platform alerts, health checks)
///   Billing  → billing@scripe.org       (invoices, dunning, payment confirmations)
///   Marketing→ hello@scripe.org         (trial welcome, re-engagement)
///   Support  → support@scripe.org  (onboarding, helpdesk)
///   Security → security@scripe.org (vulnerabilities, incidents)
///   Privacy  → privacy@scripe.org  (GDPR/CCPA, DSR requests)
///   Compliance→ compliance@scripe.org (audits, regulations)
///   Default  → support@scripe.org  (fallback)
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Email";

    [Required]
    public string Host { get; set; } = null!;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    [Required]
    public string FromName { get; set; } = null!;

    [Required]
    [EmailAddress]
    public string FromEmail { get; set; } = null!;

    /// <summary>
    /// SMTP authenticated login (the Google Workspace account that owns Send As aliases).
    /// Loaded from environment variable / secrets.
    /// </summary>
    public string? User { get; set; }

    /// <summary>
    /// SMTP app password for the authenticated login account.
    /// Loaded from environment variable / secrets.
    /// </summary>
    public string? Pass { get; set; }

    /// <summary>
    /// "Dev" or "Prod" — Dev mode logs emails instead of sending.
    /// </summary>
    public string Mode { get; set; } = "Dev";

    public bool EnableSsl { get; set; } = true;

    /// <summary>
    /// Number of minutes to delay manual email sends.
    /// During this window, pending emails can be cancelled.
    /// Set to 0 to send immediately. Default: 5 minutes.
    /// </summary>
    public int ManualEmailDelayMinutes { get; set; } = 5;

    /// <summary>
    /// Per-role From: address overrides.
    /// Key = EmailSenderRole name (e.g. "Auth", "Sales", "Ops", "Billing", "Marketing", "Support").
    /// If a role key is absent, falls back to the primary <see cref="FromEmail"/> / <see cref="FromName"/>.
    /// </summary>
    public Dictionary<string, EmailSenderProfile> Senders { get; set; } = new();

    /// <summary>
    /// Resolves the effective From: address for the given role name.
    /// Falls back to the primary FromEmail if the role has no profile configured.
    /// </summary>
    public (string Email, string Name) ResolveFrom(string roleName)
    {
        if (Senders.TryGetValue(roleName, out var profile)
            && !string.IsNullOrWhiteSpace(profile.FromEmail))
        {
            return (profile.FromEmail, profile.FromName ?? FromName);
        }
        return (FromEmail, FromName);
    }
}

