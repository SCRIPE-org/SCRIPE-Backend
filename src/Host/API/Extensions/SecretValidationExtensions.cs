using Core.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace API.Extensions;

/// <summary>
/// Startup secret validation.
///
/// .NET IConfiguration automatically overlays environment variables:
///   • Jwt__Secret                  → overrides Jwt:Secret
///   • IdEncryption__Key            → overrides IdEncryption:Key
///   • Database__ConnectionString   → overrides Database:ConnectionString
///   • Email__Pass                  → overrides Email:Pass
///   • Csrf__Secret                 → overrides Csrf:Secret
///   • SignupSecurity__HmacKey      → overrides SignupSecurity:HmacKey
///   • Verification__VerifierKey    → overrides Verification:VerifierKey
///   • Security__InternalApiKey     → overrides Security:InternalApiKey
///
/// In development: appsettings.json / appsettings.Development.json values are used directly.
/// In production (Render): set env vars in Render dashboard → they auto-override.
///
/// This class validates that production environments don't use placeholder secrets.
/// The app will CRASH AT STARTUP with a descriptive error if placeholders are detected.
/// </summary>
public static class SecretValidationExtensions
{
    private const string PlaceholderPrefix = "change-this";

    private static readonly string[] ForbiddenProductionSettingsKeys =
    [
        "GeoIp:OriginVerificationSecret",
        "BlobStorage:AwsAccessKey",
        "BlobStorage:AwsSecretKey",
        "CustomFields:EncryptionKey",
        "Webhooks:SecretEncryptionKey",
        "Webhooks:PreviousSecretEncryptionKeys",
        "Email:Resend:ApiKey",
        "Email:Pass",
        "Email:Smtp:Pass",
        "Stripe:SecretKey",
        "Stripe:WebhookSecret",
        "Stripe:ConnectWebhookSecret",
        "PayPal:ClientSecret",
        "Paymob:ApiKey",
        "Paymob:HmacSecret",
        "Sms:AccountSid",
        "Sms:AuthToken",
        "SmsSettings:AccountSid",
        "SmsSettings:AuthToken",
        "EventBus:RabbitMqPassword",
        "EventBus:RabbitMqConnectionString",
    ];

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
    ///   Verification__VerifierKey → Verification:VerifierKey
    /// </summary>
    /// <param name="builder">The web application builder whose configuration is validated at startup.</param>
    /// <returns>The validated <see cref="WebApplicationBuilder"/> for fluent chaining.</returns>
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
            errors.Add("Jwt:Secret is not configured. Set the 'Jwt__Secret' environment variable.");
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
        else if (IsConfiguredInProductionAppSettings(builder.Configuration, "Jwt:Secret"))
        {
            errors.Add(
                "Jwt:Secret is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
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
        else if (idKey.Length < 32)
        {
            errors.Add(
                $"IdEncryption:Key is too short ({idKey.Length} chars). "
                    + "Must be at least 32 characters."
            );
        }
        else if (IsConfiguredInProductionAppSettings(builder.Configuration, "IdEncryption:Key"))
        {
            errors.Add(
                "IdEncryption:Key is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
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
        else if (
            IsConfiguredInProductionAppSettings(builder.Configuration, "Database:ConnectionString")
        )
        {
            errors.Add(
                "Database:ConnectionString is present in appsettings.Production.json. Move it to an external secret provider and rotate credentials if shared."
            );
        }

        if (
            IsConfiguredInProductionAppSettings(
                builder.Configuration,
                "Database:MigrationConnectionString"
            )
        )
        {
            errors.Add(
                "Database:MigrationConnectionString is present in appsettings.Production.json. Move it to an external secret provider and rotate credentials if shared."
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
        else if (csrfSecret.Length < 32)
        {
            errors.Add(
                $"Csrf:Secret is too short ({csrfSecret.Length} chars). "
                    + "Must be at least 32 characters."
            );
        }
        else if (IsConfiguredInProductionAppSettings(builder.Configuration, "Csrf:Secret"))
        {
            errors.Add(
                "Csrf:Secret is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
            );
        }

        // ─── OTP verifier key ────────────────────────────────────────
        var otpVerifierKey = config["Verification:VerifierKey"];
        if (string.IsNullOrWhiteSpace(otpVerifierKey))
        {
            errors.Add(
                "Verification:VerifierKey is not configured. Set the 'Verification__VerifierKey' environment variable."
            );
        }
        else if (otpVerifierKey.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Verification:VerifierKey contains a placeholder value. Set 'Verification__VerifierKey' to a dedicated secret of at least 32 characters."
            );
        }
        else if (otpVerifierKey.Length < 32)
        {
            errors.Add(
                $"Verification:VerifierKey is too short ({otpVerifierKey.Length} chars). Must be at least 32 characters for HMAC-SHA256."
            );
        }
        else if (
            IsConfiguredInProductionAppSettings(builder.Configuration, "Verification:VerifierKey")
        )
        {
            errors.Add(
                "Verification:VerifierKey is present in appsettings.Production.json. Move it to an external secret provider."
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
        else if (signupHmacKey.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "SignupSecurity:HmacKey contains a placeholder value. "
                    + "Set the 'SignupSecurity__HmacKey' environment variable to a real key (min 32 chars)."
            );
        }
        else if (signupHmacKey.Length < 32)
        {
            errors.Add(
                $"SignupSecurity:HmacKey is too short ({signupHmacKey.Length} chars). "
                    + "Must be at least 32 characters."
            );
        }
        else if (
            IsConfiguredInProductionAppSettings(builder.Configuration, "SignupSecurity:HmacKey")
        )
        {
            errors.Add(
                "SignupSecurity:HmacKey is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
            );
        }

        // ─── Internal Service API Key ────────────────────────────────
        var internalApiKey = config[InternalServiceOnlyFilter.InternalApiKeyConfigPath];
        if (string.IsNullOrWhiteSpace(internalApiKey))
        {
            errors.Add(
                "Security:InternalApiKey is not configured. "
                    + "Set the 'Security__InternalApiKey' environment variable."
            );
        }
        else if (InternalApiKeyProvider.IsKnownDevelopmentOrPlaceholderKey(internalApiKey))
        {
            errors.Add(
                "Security:InternalApiKey contains a development or placeholder value. "
                    + "Set the 'Security__InternalApiKey' environment variable to a real secret (min 32 chars)."
            );
        }
        else if (internalApiKey.Length < 32)
        {
            errors.Add(
                $"Security:InternalApiKey is too short ({internalApiKey.Length} chars). "
                    + "Must be at least 32 characters for HMAC-SHA256."
            );
        }
        else if (InternalApiKeyProvider.IsConfiguredInProductionAppSettings(builder.Configuration))
        {
            errors.Add(
                "Security:InternalApiKey is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
            );
        }

        // ─── Infrastructure, Email, Payment & Module DB Secrets Must Never Live In Production JSON ──
        foreach (var forbiddenKey in ForbiddenProductionSettingsKeys)
        {
            if (IsConfiguredInProductionAppSettings(builder.Configuration, forbiddenKey))
            {
                errors.Add(
                    $"{forbiddenKey} is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
                );
            }
        }

        foreach (
            var moduleConnKey in GetConfiguredProductionModuleConnectionKeys(builder.Configuration)
        )
        {
            errors.Add(
                $"{moduleConnKey} is present in appsettings.Production.json. Move it to an external secret provider and rotate credentials if shared."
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
                    if (
                        !string.IsNullOrEmpty(fallbackPass)
                        && fallbackPass.StartsWith("re_", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        resendKey = fallbackPass;
                    }
                }

                if (
                    Communication.Infrastructure.Services.ResendEmailSender.IsMissingOrPlaceholderApiKey(
                        resendKey
                    )
                )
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

        if (!builder.Environment.IsEnvironment("Testing"))
        {
            ValidateDistributedLockConfiguration(config, errors);
            ValidateSmsConfiguration(config, errors);
            ValidateEventBusCredentials(config, errors);
            ValidateWebhookSecretEncryptionConfiguration(config, builder.Environment, errors);
        }

        CentralFederationSecretValidator.Validate(
            builder.Environment,
            config,
            errors,
            IsConfiguredInProductionAppSettings
        );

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

    private static void ValidateDistributedLockConfiguration(
        IConfiguration config,
        List<string> errors
    )
    {
        var cacheMode = config["Cache:Mode"]?.Trim();
        if (!string.Equals(cacheMode, "Redis", StringComparison.OrdinalIgnoreCase))
            return;

        var lockProvider = config["DistributedLock:Provider"]?.Trim();
        var allowInMemory = config.GetValue<bool>(
            "DistributedLock:AllowInMemoryForSingleInstance",
            defaultValue: false
        );

        if (
            !allowInMemory
            && !string.Equals(lockProvider, "Redis", StringComparison.OrdinalIgnoreCase)
        )
        {
            errors.Add(
                "DistributedLock:Provider must be 'Redis' when Cache:Mode is 'Redis' outside Development/Testing. "
                    + "Set 'DistributedLock__Provider=Redis' or explicitly set 'DistributedLock__AllowInMemoryForSingleInstance=true' for single-instance mode."
            );
        }
    }

    private static void ValidateSmsConfiguration(IConfiguration config, List<string> errors)
    {
        var smsMode = (config["Sms:Mode"] ?? config["SmsSettings:Mode"])?.Trim();
        if (string.IsNullOrWhiteSpace(smsMode))
            return;

        if (string.Equals(smsMode, "Dev", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Sms:Mode cannot be 'Dev' outside Development/Testing. "
                    + "Set 'Sms__Mode=Disabled' or configure Twilio credentials with 'Sms__Mode=Prod'."
            );
            return;
        }

        var isEnabledSmsMode =
            string.Equals(smsMode, "Prod", StringComparison.OrdinalIgnoreCase)
            || string.Equals(smsMode, "Twilio", StringComparison.OrdinalIgnoreCase)
            || string.Equals(smsMode, "Enabled", StringComparison.OrdinalIgnoreCase);

        if (!isEnabledSmsMode)
            return;

        var accountSid = (config["Sms:AccountSid"] ?? config["SmsSettings:AccountSid"])?.Trim();
        var authToken = (config["Sms:AuthToken"] ?? config["SmsSettings:AuthToken"])?.Trim();
        var fromNumber = (config["Sms:FromNumber"] ?? config["SmsSettings:FromNumber"])?.Trim();

        if (IsMissingOrPlaceholderCredential(accountSid))
        {
            errors.Add(
                $"Sms:AccountSid is missing or placeholder while Sms:Mode is '{smsMode}'. Set 'Sms__AccountSid'."
            );
        }

        if (IsMissingOrPlaceholderCredential(authToken))
        {
            errors.Add(
                $"Sms:AuthToken is missing or placeholder while Sms:Mode is '{smsMode}'. Set 'Sms__AuthToken'."
            );
        }

        if (IsMissingOrPlaceholderCredential(fromNumber))
        {
            errors.Add(
                $"Sms:FromNumber is missing or placeholder while Sms:Mode is '{smsMode}'. Set 'Sms__FromNumber'."
            );
        }
    }

    private static void ValidateEventBusCredentials(IConfiguration config, List<string> errors)
    {
        var eventBusProvider = config["EventBus:Provider"]?.Trim();
        if (!string.Equals(eventBusProvider, "RabbitMQ", StringComparison.OrdinalIgnoreCase))
            return;

        var connectionString = config["EventBus:RabbitMqConnectionString"]?.Trim();
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            if (IsMissingOrPlaceholderCredential(connectionString))
            {
                errors.Add(
                    "EventBus:RabbitMqConnectionString contains a placeholder value while EventBus:Provider is 'RabbitMQ'."
                );
            }

            return;
        }

        var username = config["EventBus:RabbitMqUsername"]?.Trim();
        var password = config["EventBus:RabbitMqPassword"]?.Trim();

        if (
            IsMissingOrPlaceholderCredential(username)
            || string.Equals(username, "guest", StringComparison.OrdinalIgnoreCase)
        )
        {
            errors.Add(
                "EventBus:RabbitMqUsername is missing or uses the forbidden default 'guest' while EventBus:Provider is 'RabbitMQ'. "
                    + "Set 'EventBus__RabbitMqUsername' (or 'EventBus__RabbitMqConnectionString')."
            );
        }

        if (
            IsMissingOrPlaceholderCredential(password)
            || string.Equals(password, "guest", StringComparison.OrdinalIgnoreCase)
        )
        {
            errors.Add(
                "EventBus:RabbitMqPassword is missing or uses the forbidden default 'guest' while EventBus:Provider is 'RabbitMQ'. "
                    + "Set 'EventBus__RabbitMqPassword' (or 'EventBus__RabbitMqConnectionString')."
            );
        }
    }

    private static void ValidateWebhookSecretEncryptionConfiguration(
        IConfiguration config,
        IHostEnvironment environment,
        List<string> errors
    )
    {
        try
        {
            new AesGcmWebhookSecretProtector(config, environment).ValidateConfiguration();
        }
        catch (InvalidOperationException ex)
        {
            errors.Add(ex.Message);
        }
    }

    private static bool IsMissingOrPlaceholderCredential(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var trimmed = value.Trim();
        return trimmed.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("REPLACE_WITH_", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsConfiguredInProductionAppSettings(
        IConfiguration configuration,
        string key
    )
    {
        if (configuration is not IConfigurationRoot root)
            return false;

        foreach (var provider in root.Providers)
        {
            if (
                provider is not JsonConfigurationProvider json
                || !string.Equals(
                    System.IO.Path.GetFileName(json.Source.Path),
                    "appsettings.Production.json",
                    StringComparison.OrdinalIgnoreCase
                )
                || !provider.TryGet(key, out var value)
                || string.IsNullOrWhiteSpace(value)
                || value.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static IEnumerable<string> GetConfiguredProductionModuleConnectionKeys(
        IConfiguration configuration
    )
    {
        if (configuration is not IConfigurationRoot root)
            yield break;

        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in root.Providers)
        {
            if (
                provider is not JsonConfigurationProvider json
                || !string.Equals(
                    System.IO.Path.GetFileName(json.Source.Path),
                    "appsettings.Production.json",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                continue;
            }

            foreach (
                var moduleKey in provider
                    .GetChildKeys([], "Database:Modules")
                    .Distinct(StringComparer.OrdinalIgnoreCase)
            )
            {
                foreach (var suffix in new[] { "ConnectionString", "MigrationConnectionString" })
                {
                    var fullKey = $"Database:Modules:{moduleKey}:{suffix}";
                    if (
                        provider.TryGet(fullKey, out var value)
                        && !string.IsNullOrWhiteSpace(value)
                        && reported.Add(fullKey)
                    )
                    {
                        yield return fullKey;
                    }
                }
            }
        }
    }
}
