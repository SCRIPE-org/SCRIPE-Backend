using System.ComponentModel.DataAnnotations;

namespace Communication.Infrastructure.Settings;

/// <summary>
/// Per-role sender alias profile.
/// </summary>
public sealed class EmailSenderProfile
{
    [EmailAddress]
    public string? FromEmail { get; set; }
    public string? FromName { get; set; }
}

/// <summary>
/// Settings specific to the Resend (HTTPS API) email provider.
/// </summary>
public sealed class ResendSettings
{
    /// <summary>
    /// Resend API Key (starts with re_).
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Resend Base API URL (defaults to https://api.resend.com).
    /// </summary>
    public string ApiUrl { get; set; } = "https://api.resend.com";
}

/// <summary>
/// Settings specific to the standard SMTP email provider (Google Workspace, Brevo, Postmark, etc.).
/// </summary>
public sealed class SmtpSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Pass { get; set; }
    public bool EnableSsl { get; set; } = true;
}

/// <summary>
/// Email service configuration settings.
/// Supports pluggable providers: "Resend", "Smtp", or "Dev".
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Email";

    /// <summary>
    /// Active email provider: "Resend", "Smtp", or "Dev".
    /// If omitted, falls back to legacy Mode: "Prod" -> "Resend", "Dev" -> "Dev".
    /// </summary>
    public string Provider { get; set; } = "Resend";

    /// <summary>
    /// Default sender name.
    /// </summary>
    [Required]
    public string FromName { get; set; } = "SCRIPE";

    /// <summary>
    /// Default sender address.
    /// </summary>
    [Required]
    [EmailAddress]
    public string FromEmail { get; set; } = "support@mail.scripe.org";

    /// <summary>
    /// Operational mode ("Prod" or "Dev").
    /// </summary>
    public string Mode { get; set; } = "Prod";

    /// <summary>
    /// Delay in minutes before dispatching manual emails.
    /// </summary>
    public int ManualEmailDelayMinutes { get; set; } = 5;

    /// <summary>
    /// Role-based sender aliases (Auth, Billing, Sales, Ops, Support, etc.).
    /// </summary>
    public Dictionary<string, EmailSenderProfile> Senders { get; set; } = new();

    /// <summary>
    /// Configuration for the Resend provider (HTTPS).
    /// </summary>
    public ResendSettings Resend { get; set; } = new();

    /// <summary>
    /// Configuration for the SMTP provider.
    /// </summary>
    public SmtpSettings Smtp { get; set; } = new();

    // ── Backward-compatible flat properties ──────────────────────────────────
    // Allows legacy appsettings and flat environment variables (Email__Host, Email__Port, etc.)
    // to populate Smtp settings automatically without breaking existing environments.
    public string Host
    {
        get => Smtp.Host;
        set => Smtp.Host = value ?? "";
    }

    public int Port
    {
        get => Smtp.Port;
        set => Smtp.Port = value;
    }

    public string? User
    {
        get => Smtp.User;
        set => Smtp.User = value;
    }

    public string? Pass
    {
        get => Smtp.Pass;
        set => Smtp.Pass = value;
    }

    public bool EnableSsl
    {
        get => Smtp.EnableSsl;
        set => Smtp.EnableSsl = value;
    }

    /// <summary>
    /// Resolves the sender email and name for the given role profile,
    /// falling back to the primary FromEmail and FromName.
    /// </summary>
    public (string Email, string Name) ResolveFrom(string roleName)
    {
        if (
            Senders.TryGetValue(roleName, out var profile)
            && !string.IsNullOrWhiteSpace(profile.FromEmail)
        )
        {
            return (profile.FromEmail, profile.FromName ?? FromName);
        }
        return (FromEmail, FromName);
    }
}
