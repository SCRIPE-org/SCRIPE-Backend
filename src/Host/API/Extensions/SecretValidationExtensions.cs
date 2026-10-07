

namespace API.Extensions;

/// <summary>
/// S0.16: Startup secret validation.
///
/// .NET IConfiguration automatically overlays environment variables:
///   • Jwt__Secret       → overrides Jwt:Secret
///   • IdEncryption__Key  → overrides IdEncryption:Key
///   • Database__ConnectionString → overrides Database:ConnectionString
///   • Email__Pass        → overrides Email:Pass
///   • Csrf__Secret        → overrides Csrf:Secret
///   • SignupSecurity__HmacKey → overrides SignupSecurity:HmacKey
///
/// In development: appsettings.json values are used directly.
/// In production (Render): set env vars in Render dashboard → they auto-override.
///
/// This class validates that production environments don't use placeholder secrets.
/// The app will CRASH AT STARTUP with a descriptive error if placeholders are detected.
/// </summary>
public static class SecretValidationExtensions
{
    private const string PlaceholderPrefix = "change-this";

    /// <summary>
    /// Validate that production environments have real secrets configured.
    /// Call this during application startup.
    ///
    /// Environment variable mapping (set these in Render dashboard):
    ///   Jwt__Secret               → Jwt:Secret
    ///   Jwt__Issuer               → Jwt:Issuer
    ///   IdEncryption__Key         → IdEncryption:Key
    ///   Database__ConnectionString → Database:ConnectionString
    ///   Email__Pass               → Email:Pass
    ///   Email__User               → Email:User
    ///   Csrf__Secret              → Csrf:Secret
    ///   SignupSecurity__HmacKey   → SignupSecurity:HmacKey
    /// </summary>
    public static WebApplicationBuilder ValidateProductionSecrets(
        this WebApplicationBuilder builder
    )
    {
        // Only enforce in non-development environments
        if (builder.Environment.IsDevelopment())
            return builder;

        var config = builder.Configuration;
        var errors = new List<string>();

        // ─── JWT Secret ──────────────────────────────────────────────
        var jwtSecret = config["Jwt:Secret"];
        if (string.IsNullOrEmpty(jwtSecret))
        {
            errors.Add(
                "Jwt:Secret is not configured. Set the 'Jwt__Secret' environment variable."
            );
        }
        else if (jwtSecret.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Jwt:Secret contains a placeholder value. "
                    + "Set the 'Jwt__Secret' environment variable to a real secret (min 32 chars)."
            );
        }
        else if (jwtSecret.Length < 32)
        {
            errors.Add(
                $"Jwt:Secret is too short ({jwtSecret.Length} chars). "
                    + "Must be at least 32 characters for HMAC-SHA256."
            );
        }

        // ─── ID Encryption Key ───────────────────────────────────────
        var idKey = config["IdEncryption:Key"];
        if (string.IsNullOrEmpty(idKey))
        {
            errors.Add(
                "IdEncryption:Key is not configured. Set the 'IdEncryption__Key' environment variable."
            );
        }
        else if (idKey.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "IdEncryption:Key contains a placeholder value. "
                    + "Set the 'IdEncryption__Key' environment variable to a real key (min 32 chars)."
            );
        }

        // ─── Database Connection String ──────────────────────────────
        var dbConn = config["Database:ConnectionString"];
        if (string.IsNullOrEmpty(dbConn))
        {
            errors.Add(
                "Database:ConnectionString is not configured. "
                    + "Set the 'Database__ConnectionString' environment variable."
            );
        }

        // ─── CSRF Secret ─────────────────────────────────────────────
        var csrfSecret = config["Csrf:Secret"];
        if (string.IsNullOrEmpty(csrfSecret))
        {
            errors.Add(
                "Csrf:Secret is not configured. Set the 'Csrf__Secret' environment variable."
            );
        }
        else if (csrfSecret.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Csrf:Secret contains a placeholder value. "
                    + "Set the 'Csrf__Secret' environment variable to a real secret (min 32 chars)."
            );
        }

        // ─── Signup HMAC Key ─────────────────────────────────────────
        var signupHmacKey = config["SignupSecurity:HmacKey"];
        if (string.IsNullOrEmpty(signupHmacKey))
        {
            errors.Add(
                "SignupSecurity:HmacKey is not configured. "
                    + "Set the 'SignupSecurity__HmacKey' environment variable."
            );
        }

        // ─── Email Credentials (only when email sending isn't stubbed out) ──
        var emailMode = config["Email:Mode"];
        if (!string.Equals(emailMode, "Dev", StringComparison.OrdinalIgnoreCase))
        {
            var emailProvider = config["Email:Provider"];
            if (string.Equals(emailProvider, "Resend", StringComparison.OrdinalIgnoreCase))
            {
                var resendKey = config["Email:Resend:ApiKey"];
                if (string.IsNullOrEmpty(resendKey))
                {
                    var fallbackPass = config["Email:Pass"];
                    if (!string.IsNullOrEmpty(fallbackPass) && fallbackPass.StartsWith("re_", StringComparison.OrdinalIgnoreCase))
                    {
                        resendKey = fallbackPass;
                    }
                }

                if (string.IsNullOrEmpty(resendKey))
                {
                    errors.Add(
                        "Email:Resend:ApiKey is not configured (Email:Provider is 'Resend'). "
                            + "Set the 'Email__Resend__ApiKey' environment variable."
                    );
                }
            }
            else
            {
                var emailPass = config["Email:Pass"] ?? config["Email:Smtp:Pass"];
                if (string.IsNullOrEmpty(emailPass))
                {
                    errors.Add(
                        "Email:Pass is not configured (Email:Mode is not 'Dev'). "
                            + "Set the 'Email__Pass' or 'Email__Smtp__Pass' environment variable."
                    );
                }
            }
        }

        // ─── Throw if any issues ─────────────────────────────────────
        if (errors.Count > 0)
        {
            var message = string.Join(
                Environment.NewLine,
                [
                    "═══════════════════════════════════════════════════════════════",
                    $" {config["Branding:PlatformName"] ?? "SCRIPE"} SECURITY: Production secret validation FAILED",
                    "═══════════════════════════════════════════════════════════════",
                    "",
                    .. errors.Select(e => $" ✗ {e}"),
                    "",
                    " How to fix:",
                    "   1. Go to your hosting dashboard (e.g., Render → Environment)",
                    "   2. Add the environment variables listed above",
                    "   3. Redeploy the application",
                    "",
                    " Env var mapping: 'Section__Key' overrides 'Section:Key' in appsettings.",
                    " Example: 'Jwt__Secret' overrides 'Jwt:Secret'",
                    "═══════════════════════════════════════════════════════════════",
                ]
            );

            throw new InvalidOperationException(message);
        }

        return builder;
    }
}
