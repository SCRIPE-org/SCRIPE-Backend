using System.ComponentModel.DataAnnotations;

namespace Communication.Infrastructure.Settings;

/// <summary>
/// SMS service configuration settings (Twilio).
/// </summary>
public sealed class SmsSettings
{
    public const string SectionName = "SmsSettings";

    /// <summary>
    /// Twilio Account SID.
    /// </summary>
    public string? AccountSid { get; set; }

    /// <summary>
    /// Twilio Auth Token.
    /// </summary>
    public string? AuthToken { get; set; }

    /// <summary>
    /// Twilio phone number to send SMS from.
    /// </summary>
    public string? FromNumber { get; set; }

    /// <summary>
    /// "Dev" or "Prod" - Dev mode logs SMS instead of sending.
    /// </summary>
    public string Mode { get; set; } = "Dev";
}
