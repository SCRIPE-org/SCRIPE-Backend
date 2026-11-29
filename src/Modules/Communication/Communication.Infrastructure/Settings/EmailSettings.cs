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
    public string? ApiKey { get; set; }
    public string ApiUrl { get; set; } = "https://api.resend.com";
}

/// <summary>
/// Settings specific to the standard SMTP email provider.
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

    public string Provider { get; set; } = "Resend";

    [Required]
    public string FromName { get; set; } = "SCRIPE";

    [Required]
    [EmailAddress]
    public string FromEmail { get; set; } = "support@mail.scripe.org";

    public string Mode { get; set; } = "Prod";

    public int ManualEmailDelayMinutes { get; set; } = 5;

    /// <summary>
    /// Role-based sender aliases (Auth, Billing, Sales, Ops, Support, etc.) using case-insensitive keys.
    /// </summary>
    public Dictionary<string, EmailSenderProfile> Senders { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public ResendSettings Resend { get; set; } = new();

    public SmtpSettings Smtp { get; set; } = new();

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
    /// Resolves the sender email and name for the given role profile (case-insensitively),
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

        var match = Senders.FirstOrDefault(kvp =>
            string.Equals(kvp.Key, roleName, StringComparison.OrdinalIgnoreCase)
        );
        if (match.Value is not null && !string.IsNullOrWhiteSpace(match.Value.FromEmail))
        {
            return (match.Value.FromEmail, match.Value.FromName ?? FromName);
        }

        return (FromEmail, FromName);
    }
}
