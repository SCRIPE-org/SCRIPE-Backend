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
/// Email service configuration settings.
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

    public string? User { get; set; }
    public string? Pass { get; set; }
    public string Mode { get; set; } = "Dev";
    public bool EnableSsl { get; set; } = true;
    public int ManualEmailDelayMinutes { get; set; } = 5;

    public Dictionary<string, EmailSenderProfile> Senders { get; set; } = new();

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
