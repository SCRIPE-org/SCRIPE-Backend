using System.ComponentModel.DataAnnotations;

namespace Identity.Infrastructure.Settings;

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

    /// <summary>
    /// Username for SMTP auth - loaded from environment variable.
    /// </summary>
    public string? User { get; set; }

    /// <summary>
    /// Password for SMTP auth - loaded from environment variable.
    /// </summary>
    public string? Pass { get; set; }

    /// <summary>
    /// "Dev" or "Prod" - Dev mode logs emails instead of sending.
    /// </summary>
    public string Mode { get; set; } = "Dev";

    public bool EnableSsl { get; set; } = true;

    /// <summary>
    /// Number of minutes to delay manual email sends.
    /// During this window, pending emails can be cancelled.
    /// Set to 0 to send immediately. Default: 5 minutes.
    /// </summary>
    public int ManualEmailDelayMinutes { get; set; } = 5;
}
