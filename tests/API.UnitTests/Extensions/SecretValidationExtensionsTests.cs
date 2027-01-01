using System.Text.Json;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace API.UnitTests.Extensions;

/// <summary>
/// Unit tests verifying fail-closed production secret validation and rejection of plaintext secrets
/// inside committed production configuration files.
/// </summary>
public sealed class SecretValidationExtensionsTests
{
    private static WebApplicationBuilder CreateProductionBuilder(string? verifierKey)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "unit-test-jwt-signing-secret-with-32-chars",
                ["IdEncryption:Key"] = "unit-test-id-encryption-secret-with-32-chars",
                ["Database:ConnectionString"] = "Host=localhost;Database=test",
                ["Csrf:Secret"] = "unit-test-csrf-secret-with-at-least-32-chars",
                ["SignupSecurity:HmacKey"] = "unit-test-signup-secret-with-at-least-32-chars",
                ["Security:InternalApiKey"] = "unit-test-internal-api-key-with-at-least-32-chars",
                ["Verification:VerifierKey"] = verifierKey,
                ["Email:Mode"] = "Dev",
                ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                ["Saml:IdpEntityId"] = "https://api.scripe.org/api/v1/auth/saml/metadata",
            }
        );
        return builder;
    }

    /// <summary>
    /// Verifies that missing OTP verifier keys fail production secret validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsMissingOtpVerifierKey()
    {
        var builder = CreateProductionBuilder(null);

        var act = () => builder.ValidateProductionSecrets();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Verification__VerifierKey*");
    }

    /// <summary>
    /// Verifies that placeholder OTP verifier keys fail production secret validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsPlaceholderOtpVerifierKey()
    {
        var builder = CreateProductionBuilder(
            "change-this-to-a-local-otp-verifier-key-min-32-chars"
        );

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:VerifierKey contains a placeholder*");
    }

    /// <summary>
    /// Verifies that OTP verifier keys shorter than 32 characters fail production secret validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsShortOtpVerifierKey()
    {
        var builder = CreateProductionBuilder("too-short");

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:VerifierKey is too short*");
    }

    /// <summary>
    /// Verifies that whitespace-only OTP verifier keys fail production secret validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsWhitespaceOtpVerifierKey()
    {
        var builder = CreateProductionBuilder(new string(' ', 32));

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:VerifierKey is not configured*");
    }

    /// <summary>
    /// Verifies that valid 32+ character OTP verifier keys pass production secret validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_AcceptsDedicatedOtpVerifierKey()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");

        var result = builder.ValidateProductionSecrets();

        result.Should().BeSameAs(builder);
    }

    /// <summary>
    /// Verifies that JWT and OTP secrets present inside appsettings.Production.json fail validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsJwtAndOtpKeysFromProductionSettingsFile()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                new
                {
                    Jwt = new { Secret = "unit-test-production-jwt-secret-with-32-chars" },
                    Verification = new
                    {
                        VerifierKey = "unit-test-production-otp-key-with-at-least-32-chars",
                    },
                }
            )
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);

        try
        {
            var act = () => builder.ValidateProductionSecrets();

            var exception = act.Should().Throw<InvalidOperationException>().Which;
            exception
                .Message.Should()
                .Contain("Jwt:Secret is present in appsettings.Production.json");
            exception
                .Message.Should()
                .Contain("Verification:VerifierKey is present in appsettings.Production.json");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that secrets in appsettings.Production.json fail validation even when environment overrides exist.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsKeysInProductionSettingsEvenWhenEnvironmentOverridesThem()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                new
                {
                    Jwt = new { Secret = "unit-test-production-jwt-secret-with-32-chars" },
                    Verification = new
                    {
                        VerifierKey = "unit-test-production-otp-key-with-at-least-32-chars",
                    },
                }
            )
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "unit-test-environment-jwt-secret-with-32-chars",
                ["Verification:VerifierKey"] = "unit-test-environment-otp-verifier-key-32-chars",
            }
        );

        try
        {
            var act = () => builder.ValidateProductionSecrets();

            var exception = act.Should().Throw<InvalidOperationException>().Which;
            exception
                .Message.Should()
                .Contain("Jwt:Secret is present in appsettings.Production.json");
            exception
                .Message.Should()
                .Contain("Verification:VerifierKey is present in appsettings.Production.json");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that production startup rejects plaintext infrastructure and encryption secrets
    /// inside appsettings.Production.json even when environment variables override them.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsPlaintextInfrastructureSecretsInProductionSettingsFile()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                new
                {
                    GeoIp = new { OriginVerificationSecret = "cf_sec_plain_test_value" },
                    Csrf = new { Secret = "plain-csrf-secret-value-at-least-32-characters" },
                    SignupSecurity = new
                    {
                        HmacKey = "plain-signup-hmac-key-value-at-least-32-chars",
                    },
                    Database = new { ConnectionString = "Host=prod.db;Password=plain-pass;" },
                    IdEncryption = new { Key = "plain-id-encryption-key-at-least-32-chars" },
                    BlobStorage = new
                    {
                        AwsAccessKey = "AKIATESTACCESSKEY",
                        AwsSecretKey = "plain-aws-secret",
                    },
                    CustomFields = new { EncryptionKey = "plain-custom-fields-key-32-characters" },
                }
            )
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["GeoIp:OriginVerificationSecret"] = "env-override-cf-secret",
                ["Csrf:Secret"] = "unit-test-environment-csrf-secret-32-chars",
                ["SignupSecurity:HmacKey"] = "unit-test-environment-signup-key-32-chars",
                ["Database:ConnectionString"] = "Host=env-db;Database=scripe;Username=u;Password=p",
                ["IdEncryption:Key"] = "unit-test-environment-id-key-with-32-chars",
                ["BlobStorage:AwsAccessKey"] = "env-access-key",
                ["BlobStorage:AwsSecretKey"] = "env-secret-key",
                ["CustomFields:EncryptionKey"] = "unit-test-environment-cf-key-32-characters",
            }
        );

        try
        {
            var act = () => builder.ValidateProductionSecrets();

            var exception = act.Should().Throw<InvalidOperationException>().Which;
            exception.Message.Should().Contain("GeoIp:OriginVerificationSecret");
            exception.Message.Should().Contain("Csrf:Secret");
            exception.Message.Should().Contain("SignupSecurity:HmacKey");
            exception.Message.Should().Contain("Database:ConnectionString");
            exception.Message.Should().Contain("IdEncryption:Key");
            exception.Message.Should().Contain("BlobStorage:AwsAccessKey");
            exception.Message.Should().Contain("BlobStorage:AwsSecretKey");
            exception.Message.Should().Contain("CustomFields:EncryptionKey");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that empty string secret placeholders in appsettings.Production.json pass when
    /// actual secrets are supplied via environment overrides.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_AcceptsScrubbedEmptyPlaceholdersInProductionSettingsFile()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                new
                {
                    GeoIp = new { OriginVerificationSecret = "" },
                    Csrf = new { Secret = "" },
                    SignupSecurity = new { HmacKey = "" },
                    Database = new { ConnectionString = "" },
                    IdEncryption = new { Key = "" },
                    BlobStorage = new { AwsAccessKey = "", AwsSecretKey = "" },
                    CustomFields = new { EncryptionKey = "" },
                    Jwt = new { Secret = "" },
                    Verification = new { VerifierKey = "" },
                    Security = new { InternalApiKey = "" },
                }
            )
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "unit-test-environment-jwt-secret-with-32-chars",
                ["IdEncryption:Key"] = "unit-test-environment-id-key-with-32-chars",
                ["Database:ConnectionString"] = "Host=env-db;Database=scripe;Username=u;Password=p",
                ["Csrf:Secret"] = "unit-test-environment-csrf-secret-32-chars",
                ["SignupSecurity:HmacKey"] = "unit-test-environment-signup-key-32-chars",
                ["Security:InternalApiKey"] = "unit-test-environment-internal-api-key-32-chars",
                ["Verification:VerifierKey"] = "unit-test-environment-otp-verifier-key-32-chars",
            }
        );

        try
        {
            var result = builder.ValidateProductionSecrets();
            result.Should().BeSameAs(builder);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that short (<c>&lt; 32</c> chars) or placeholder values for
    /// <c>IdEncryption:Key</c>, <c>Csrf:Secret</c>, and <c>SignupSecurity:HmacKey</c> fail validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsShortOrPlaceholderSignupCsrfAndIdEncryptionSecrets()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["IdEncryption:Key"] = "short-id-key",
                ["Csrf:Secret"] = "short-csrf-secret",
                ["SignupSecurity:HmacKey"] = "change-this-signup-hmac-placeholder-min-32-chars",
            }
        );

        var act = () => builder.ValidateProductionSecrets();

        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("IdEncryption:Key is too short");
        exception.Message.Should().Contain("Csrf:Secret is too short");
        exception.Message.Should().Contain("SignupSecurity:HmacKey contains a placeholder");

        var shortSignupBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        shortSignupBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["SignupSecurity:HmacKey"] = "too-short-signup" }
        );

        var shortAct = () => shortSignupBuilder.ValidateProductionSecrets();
        shortAct
            .Should()
            .Throw<InvalidOperationException>()
            .Which.Message.Should()
            .Contain("SignupSecurity:HmacKey is too short");
    }

    /// <summary>
    /// Verifies that email, payment provider secrets, and non-empty module connection strings
    /// inside <c>appsettings.Production.json</c> fail production startup validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsEmailPaymentAndModuleConnectionSecretsInProductionSettingsFile()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                new
                {
                    Email = new
                    {
                        Resend = new { ApiKey = "re_plain_test_key" },
                        Pass = "plain-email-pass",
                        Smtp = new { Pass = "plain-smtp-pass" },
                    },
                    Stripe = new
                    {
                        SecretKey = "sk_live_plain",
                        WebhookSecret = "whsec_plain",
                        ConnectWebhookSecret = "whsec_connect_plain",
                    },
                    PayPal = new { ClientSecret = "paypal-plain-secret" },
                    Paymob = new { ApiKey = "paymob-plain-key", HmacSecret = "paymob-plain-hmac" },
                    Database = new
                    {
                        Modules = new
                        {
                            CRM = new
                            {
                                ConnectionString = "Host=prod.db;Database=crm;Password=plain;",
                            },
                        },
                    },
                }
            )
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Email:Resend:ApiKey"] = "re_env_override",
                ["Email:Pass"] = "env-pass",
                ["Email:Smtp:Pass"] = "env-smtp-pass",
                ["Stripe:SecretKey"] = "sk_env_override",
                ["Stripe:WebhookSecret"] = "whsec_env_override",
                ["Stripe:ConnectWebhookSecret"] = "whsec_connect_env_override",
                ["PayPal:ClientSecret"] = "env-paypal-secret",
                ["Paymob:ApiKey"] = "env-paymob-key",
                ["Paymob:HmacSecret"] = "env-paymob-hmac",
            }
        );

        try
        {
            var act = () => builder.ValidateProductionSecrets();

            var exception = act.Should().Throw<InvalidOperationException>().Which;
            exception.Message.Should().Contain("Email:Resend:ApiKey");
            exception.Message.Should().Contain("Email:Pass");
            exception.Message.Should().Contain("Email:Smtp:Pass");
            exception.Message.Should().Contain("Stripe:SecretKey");
            exception.Message.Should().Contain("Stripe:WebhookSecret");
            exception.Message.Should().Contain("Stripe:ConnectWebhookSecret");
            exception.Message.Should().Contain("PayPal:ClientSecret");
            exception.Message.Should().Contain("Paymob:ApiKey");
            exception.Message.Should().Contain("Paymob:HmacSecret");
            exception.Message.Should().Contain("Database:Modules:CRM:ConnectionString");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that missing, empty, or whitespace-only <c>Security:InternalApiKey</c> values fail production validation.
    /// </summary>
    /// <param name="internalApiKey">The missing or blank key value under test.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("                                ")]
    public void ValidateProductionSecrets_RejectsMissingOrBlankInternalApiKey(
        string? internalApiKey
    )
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Security:InternalApiKey"] = internalApiKey }
        );

        var act = () => builder.ValidateProductionSecrets();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Security__InternalApiKey*");
    }

    /// <summary>
    /// Verifies that known development and placeholder <c>Security:InternalApiKey</c> values fail production validation.
    /// </summary>
    /// <param name="internalApiKey">The disallowed development or placeholder key value under test.</param>
    [Theory]
    [InlineData("SCRIPE_DEV_INTERNAL_KEY_not_for_production")]
    [InlineData("SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment")]
    [InlineData("change-this-internal-api-key-placeholder-min-32-chars")]
    [InlineData("REPLACE_WITH_YOUR_LONG_RANDOM_SECRET_32_CHARS_MINIMUM")]
    public void ValidateProductionSecrets_RejectsKnownDevAndPlaceholderInternalApiKeys(
        string internalApiKey
    )
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Security:InternalApiKey"] = internalApiKey }
        );

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Security:InternalApiKey contains a development or placeholder value*");
    }

    /// <summary>
    /// Verifies that <c>Security:InternalApiKey</c> values shorter than 32 characters fail production validation.
    /// </summary>
    [Fact]
    public void ValidateProductionSecrets_RejectsShortInternalApiKey()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Security:InternalApiKey"] = "too-short-internal-key",
            }
        );

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Security:InternalApiKey is too short*");
    }

    /// <summary>
    /// Verifies that any non-empty <c>Security:InternalApiKey</c> in <c>appsettings.Production.json</c>
    /// fails production validation even when overridden by environment configuration.
    /// </summary>
    /// <param name="fileValue">The non-empty value placed in <c>appsettings.Production.json</c>.</param>
    [Theory]
    [InlineData("unit-test-plaintext-internal-api-key-32-characters")]
    [InlineData("SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment")]
    [InlineData("change-this-internal-api-key-placeholder-min-32-chars")]
    public void ValidateProductionSecrets_RejectsInternalApiKeyInProductionSettingsFileEvenWhenOverridden(
        string fileValue
    )
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-secret-validation-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(new { Security = new { InternalApiKey = fileValue } })
        );
        builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: false);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Security:InternalApiKey"] = "unit-test-environment-internal-api-key-32-chars",
            }
        );

        try
        {
            var act = () => builder.ValidateProductionSecrets();

            act.Should()
                .Throw<InvalidOperationException>()
                .WithMessage("*Security:InternalApiKey is present in appsettings.Production.json*");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsMemoryDistributedLockWhenRedisCacheActiveUnlessOptedIn()
    {
        var memoryLockBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        memoryLockBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["DistributedLock:Provider"] = "Memory",
            }
        );

        var actMemory = () => memoryLockBuilder.ValidateProductionSecrets();
        actMemory
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*DistributedLock:Provider must be 'Redis'*");

        var missingLockBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        missingLockBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Cache:Mode"] = "Redis" }
        );

        var actMissing = () => missingLockBuilder.ValidateProductionSecrets();
        actMissing
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*DistributedLock:Provider must be 'Redis'*");

        var redisLockBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        redisLockBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["DistributedLock:Provider"] = "Redis",
            }
        );
        redisLockBuilder.ValidateProductionSecrets().Should().BeSameAs(redisLockBuilder);

        var singleInstanceOverride = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        singleInstanceOverride.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["DistributedLock:Provider"] = "Memory",
                ["DistributedLock:AllowInMemoryForSingleInstance"] = "true",
            }
        );
        singleInstanceOverride
            .ValidateProductionSecrets()
            .Should()
            .BeSameAs(singleInstanceOverride);
    }

    [Fact]
    public void ValidateProductionSecrets_EnforcesSmsFailClosedRules()
    {
        var devSmsBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        devSmsBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Sms:Mode"] = "Dev" }
        );
        var actDev = () => devSmsBuilder.ValidateProductionSecrets();
        actDev
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Sms:Mode cannot be 'Dev'*");

        var incompleteProdSms = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        incompleteProdSms.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Sms:Mode"] = "Prod",
                ["Sms:AccountSid"] = "YOUR_TWILIO_ACCOUNT_SID",
                ["Sms:AuthToken"] = "",
                ["Sms:FromNumber"] = "",
            }
        );
        var actIncomplete = () => incompleteProdSms.ValidateProductionSecrets();
        var incompleteEx = actIncomplete.Should().Throw<InvalidOperationException>().Which;
        incompleteEx.Message.Should().Contain("Sms:AccountSid");
        incompleteEx.Message.Should().Contain("Sms:AuthToken");
        incompleteEx.Message.Should().Contain("Sms:FromNumber");

        var disabledSms = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        disabledSms.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Sms:Mode"] = "Disabled" }
        );
        disabledSms.ValidateProductionSecrets().Should().BeSameAs(disabledSms);

        var validTwilioSms = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        validTwilioSms.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Sms:Mode"] = "Prod",
                ["Sms:AccountSid"] = "AC0123456789abcdef0123456789abcdef",
                ["Sms:AuthToken"] = "twilio-prod-auth-token-secret",
                ["Sms:FromNumber"] = "+15551234567",
            }
        );
        validTwilioSms.ValidateProductionSecrets().Should().BeSameAs(validTwilioSms);
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsDefaultOrMissingRabbitMqCredentials()
    {
        var guestBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        guestBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["EventBus:Provider"] = "RabbitMQ",
                ["EventBus:RabbitMqUsername"] = "guest",
                ["EventBus:RabbitMqPassword"] = "guest",
            }
        );
        var actGuest = () => guestBuilder.ValidateProductionSecrets();
        var guestEx = actGuest.Should().Throw<InvalidOperationException>().Which;
        guestEx.Message.Should().Contain("EventBus:RabbitMqUsername");
        guestEx.Message.Should().Contain("EventBus:RabbitMqPassword");

        var missingBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        missingBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["EventBus:Provider"] = "RabbitMQ" }
        );
        var actMissing = () => missingBuilder.ValidateProductionSecrets();
        actMissing
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*EventBus:RabbitMqUsername*");

        var validBuilder = CreateProductionBuilder(
            "unit-test-dedicated-otp-verifier-key-32-characters"
        );
        validBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["EventBus:Provider"] = "RabbitMQ",
                ["EventBus:RabbitMqUsername"] = "scripe_prod_bus",
                ["EventBus:RabbitMqPassword"] = "strong-rabbit-password-12345",
            }
        );
        validBuilder.ValidateProductionSecrets().Should().BeSameAs(validBuilder);

        var optionsDefaults = new Core.Infrastructure.Events.EventBusOptions();
        optionsDefaults.RabbitMqUsername.Should().BeNull();
        optionsDefaults.RabbitMqPassword.Should().BeNull();
    }

    [Theory]
    [InlineData("Production", "your-32-character-secret-key-here")]
    [InlineData("Production", "mid-string-change-this-secret-key-32-chars")]
    [InlineData("UAT", "short")]
    public void ValidateProductionSecrets_RejectsPlaceholderOrShortWebhookEncryptionKeys(
        string environmentName,
        string badWebhookKey
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environmentName, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "unit-test-jwt-signing-secret-with-32-chars",
                ["IdEncryption:Key"] = "unit-test-id-encryption-secret-with-32-chars",
                ["Database:ConnectionString"] = "Host=localhost;Database=test",
                ["Csrf:Secret"] = "unit-test-csrf-secret-with-at-least-32-chars",
                ["SignupSecurity:HmacKey"] = "unit-test-signup-secret-with-at-least-32-chars",
                ["Security:InternalApiKey"] = "unit-test-internal-api-key-with-at-least-32-chars",
                ["Verification:VerifierKey"] = "unit-test-dedicated-otp-verifier-key-32-characters",
                ["Email:Mode"] = "Dev",
                ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                ["Saml:IdpEntityId"] = "https://api.scripe.org/api/v1/auth/saml/metadata",
                ["Webhooks:SecretEncryptionKey"] = badWebhookKey,
            }
        );

        var act = () => builder.ValidateProductionSecrets();

        act.Should().Throw<InvalidOperationException>();
    }
}
