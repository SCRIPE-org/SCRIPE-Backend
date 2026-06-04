namespace Identity.Infrastructure.Settings;

/// <summary>
/// Disposable/temporary email domain blocklist for signup protection.
/// 
/// Prevents tenant spam via throwaway email addresses.
/// Referenced by the signup validation handler to reject signups from
/// disposable email providers. Update this list periodically.
/// 
/// Config: appsettings.json → Signup.BlockDisposableEmails (default: true)
/// </summary>
public static class DisposableEmailDomains
{
    /// <summary>
    /// HashSet for O(1) lookup of blocked disposable email domains.
    /// All entries are lowercase.
    /// </summary>
    public static readonly HashSet<string> Domains = new(StringComparer.OrdinalIgnoreCase)
    {
        // High-volume throwaway providers
        "mailinator.com",
        "guerrillamail.com",
        "guerrillamail.net",
        "guerrillamail.org",
        "tempmail.com",
        "throwaway.email",
        "yopmail.com",
        "yopmail.fr",
        "10minutemail.com",
        "10minutemail.net",
        "trashmail.com",
        "trashmail.net",
        "trashmail.org",
        "sharklasers.com",
        "guerrillamailblock.com",
        "grr.la",
        "dispostable.com",
        "mailnesia.com",
        "getnada.com",
        "tempinbox.com",

        // Additional popular services
        "maildrop.cc",
        "discard.email",
        "mailcatch.com",
        "temp-mail.org",
        "fakeinbox.com",
        "mytemp.email",
        "mohmal.com",
        "emailondeck.com",
        "harakirimail.com",
        "mailsac.com",
        "mailnator.com",
        "spamgourmet.com",
        "burnermail.io",
        "inboxbear.com",

        // Other known disposable domains
        "mintemail.com",
        "receiveee.com",
        "tempail.com",
        "crazymailing.com",
        "tmail.ws",
        "throwam.com",
        "tmpmail.net",
        "tmpmail.org",
        "binkmail.com",
        "safetymail.info",
        "guerrillamail.biz",
        "guerrillamail.de",
        "spam4.me",
    };

    /// <summary>
    /// Check if an email's domain is a known disposable provider.
    /// </summary>
    /// <param name="email">Full email address (user@domain.com)</param>
    /// <returns>True if the domain is on the blocklist.</returns>
    public static bool IsDisposable(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var atIndex = email.LastIndexOf('@');
        if (atIndex < 0 || atIndex >= email.Length - 1)
            return false;

        var domain = email[(atIndex + 1)..];
        return Domains.Contains(domain);
    }
}
