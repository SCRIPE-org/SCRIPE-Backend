namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// User-agent parsing helpers for <see cref="ApproveQrSessionCommandHandler"/>.
/// </summary>
public sealed partial class ApproveQrSessionCommandHandler
{
    private static (string? Browser, string? Os) ParseUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return (null, null);

        string? browser = null;
        string? os = null;

        // Simple user agent parsing for display
        if (
            userAgent.Contains("Chrome", StringComparison.OrdinalIgnoreCase)
            && !userAgent.Contains("Edg", StringComparison.OrdinalIgnoreCase)
        )
            browser = "Chrome";
        else if (userAgent.Contains("Firefox", StringComparison.OrdinalIgnoreCase))
            browser = "Firefox";
        else if (
            userAgent.Contains("Safari", StringComparison.OrdinalIgnoreCase)
            && !userAgent.Contains("Chrome", StringComparison.OrdinalIgnoreCase)
        )
            browser = "Safari";
        else if (userAgent.Contains("Edg", StringComparison.OrdinalIgnoreCase))
            browser = "Edge";

        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            os = "Windows";
        else if (userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase))
            os = "macOS";
        else if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase))
            os = "Linux";
        else if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase))
            os = "Android";
        else if (
            userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)
        )
            os = "iOS";

        return (browser, os);
    }
}
