using System.Text.Json;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace API.UnitTests.Extensions;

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
                ["Verification:VerifierKey"] = verifierKey,
                ["Email:Mode"] = "Dev",
            }
        );
        return builder;
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsMissingOtpVerifierKey()
    {
        var builder = CreateProductionBuilder(null);

        var act = () => builder.ValidateProductionSecrets();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Verification__VerifierKey*");
    }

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

    [Fact]
    public void ValidateProductionSecrets_RejectsShortOtpVerifierKey()
    {
        var builder = CreateProductionBuilder("too-short");

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:VerifierKey is too short*");
    }

    [Fact]
    public void ValidateProductionSecrets_RejectsWhitespaceOtpVerifierKey()
    {
        var builder = CreateProductionBuilder(new string(' ', 32));

        var act = () => builder.ValidateProductionSecrets();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:VerifierKey is not configured*");
    }

    [Fact]
    public void ValidateProductionSecrets_AcceptsDedicatedOtpVerifierKey()
    {
        var builder = CreateProductionBuilder("unit-test-dedicated-otp-verifier-key-32-characters");

        var result = builder.ValidateProductionSecrets();

        result.Should().BeSameAs(builder);
    }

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
                    SignupSecurity = new { HmacKey = "plain-signup-hmac-key-value-at-least-32-chars" },
                    Database = new { ConnectionString = "Host=prod.db;Password=plain-pass;" },
                    IdEncryption = new { Key = "plain-id-encryption-key-at-least-32-chars" },
                    BlobStorage = new { AwsAccessKey = "AKIATESTACCESSKEY", AwsSecretKey = "plain-aws-secret" },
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
}
