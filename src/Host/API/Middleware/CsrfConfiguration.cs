namespace API.Middleware;

/// <summary>
/// Configuration section options for binding <c>Csrf</c> settings from <c>appsettings.json</c>.
/// </summary>
public class CsrfConfiguration
{
    /// <summary>
    /// Configuration section key name.
    /// </summary>
    public const string SectionName = "Csrf";

    /// <summary>
    /// Server-side HMAC-SHA256 secret used to sign CSRF double-submit tokens.
    /// </summary>
    public string Secret { get; set; } = string.Empty;
}
