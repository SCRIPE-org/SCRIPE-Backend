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
}
