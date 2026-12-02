using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Infrastructure.Services;
using Identity.Domain.Interfaces;
using Identity.Infrastructure;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests verifying fail-closed C# and configuration defaults across
/// <see cref="IdEncryptionOptions"/>, <see cref="TenancySettings"/>, <see cref="VerificationSettings"/>,
/// and tracked <c>src/Host/API</c> configuration templates.
/// </summary>
public sealed class SafeSecurityDefaultsAndVerificationPolicyTests
{
    [Fact]
    public void IdEncryptionService_DefaultsToFailClosedNoPlaintextFallback_AndRoundTripsValidPayloads()
    {
        var defaultOptions = new IdEncryptionOptions();
        defaultOptions.AllowLegacyPlaintextStringFallback.Should().BeFalse();

        var svc = new IdEncryptionService(
            MsOptions.Create(new IdEncryptionOptions { Key = "unit-test-aes-gcm-secret-key-32c!" })
        );
        var otherKeySvc = new IdEncryptionService(
            MsOptions.Create(new IdEncryptionOptions { Key = "different-aes-gcm-secret-key-32c!" })
        );

        var cipher = svc.EncryptString("sensitive-oauth-client-secret");
        svc.DecryptString(cipher).Should().Be("sensitive-oauth-client-secret");

        Action decryptPlaintext = () => svc.DecryptString("legacy-plaintext-secret");
        decryptPlaintext.Should().Throw<Exception>();

        Action decryptWrongKey = () => otherKeySvc.DecryptString(cipher);
        decryptWrongKey.Should().Throw<CryptographicException>();

        var optInLegacySvc = new IdEncryptionService(
            MsOptions.Create(
                new IdEncryptionOptions
                {
                    Key = "unit-test-aes-gcm-secret-key-32c!",
                    AllowLegacyPlaintextStringFallback = true,
                }
            )
        );
        optInLegacySvc
            .DecryptString("legacy-plaintext-secret")
            .Should()
            .Be("legacy-plaintext-secret");
    }

    [Fact]
    public void TenancySettings_DefaultsToCanonicalScripeVerificationAndTokenPrefixes()
    {
        var tenancy = new TenancySettings();
        tenancy.VerificationPrefix.Should().Be("_scripe-verify");
        tenancy.TokenPrefix.Should().Be("nxr_");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void VerificationSettings_EnforcesCodeLengthRangeSixToTen_AndTenMinuteResetDefault(
        int codeLength,
        bool expectedValid
    )
    {
        var defaults = new VerificationSettings();
        defaults.CodeLength.Should().Be(6);
        defaults.PasswordResetExpirationMinutes.Should().Be(10);

        var candidate = new VerificationSettings
        {
            VerifierKey = "unit-test-otp-verifier-key-with-32-chars",
            CodeLength = codeLength,
        };
        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            candidate,
            new ValidationContext(candidate),
            results,
            validateAllProperties: true
        );
        isValid.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(11)]
    public void OtpService_Constructor_RejectsCodeLengthOutsideSixToTenRange(int invalidLength)
    {
        Action construct = () =>
            _ = new OtpService(
                Substitute.For<IOtpCodeRepository>(),
                Substitute.For<IUnitOfWork>(),
                MsOptions.Create(
                    new VerificationSettings
                    {
                        VerifierKey = "unit-test-otp-verifier-key-with-32-chars",
                        CodeLength = invalidLength,
                    }
                )
            );

        construct
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Verification:CodeLength*");
    }

    [Fact]
    public void IdentityServicesAndJobs_EnforcesVerificationSettingsDataAnnotationsOnStart()
    {
        var invalidConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Verification:VerifierKey"] = "unit-test-otp-verifier-key-with-32-chars",
                    ["Verification:CodeLength"] = "4",
                }
            )
            .Build();

        var invalidServices = new ServiceCollection();
        invalidServices.AddLogging();
        invalidServices.AddIdentityServicesAndJobs(invalidConfig);
        using var invalidProvider = invalidServices.BuildServiceProvider();

        Action validateInvalidOnStart = () =>
            invalidProvider.GetRequiredService<IStartupValidator>().Validate();
        validateInvalidOnStart.Should().Throw<OptionsValidationException>();

        Action resolveInvalidOptions = () =>
            _ = invalidProvider.GetRequiredService<IOptions<VerificationSettings>>().Value;
        resolveInvalidOptions.Should().Throw<OptionsValidationException>();

        var validConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Verification:VerifierKey"] = "unit-test-otp-verifier-key-with-32-chars",
                    ["Verification:CodeLength"] = "6",
                }
            )
            .Build();

        var validServices = new ServiceCollection();
        validServices.AddLogging();
        validServices.AddIdentityServicesAndJobs(validConfig);
        using var validProvider = validServices.BuildServiceProvider();

        validProvider.GetRequiredService<IStartupValidator>().Validate();
        validProvider
            .GetRequiredService<IOptions<VerificationSettings>>()
            .Value.CodeLength.Should()
            .Be(6);
    }

    [Theory]
    [InlineData("appsettings.example.json")]
    [InlineData("appsettings.Oracle.example.json")]
    [InlineData("appsettings.PostgreSQL.example.json")]
    public void TrackedAppSettingsTemplates_ContainFailClosedEncryptionTenancyVerificationAndDataProtectionDefaults(
        string fileName
    )
    {
        var repoRoot = ResolveBackendRoot();
        var path = Path.Combine(repoRoot, "src", "Host", "API", fileName);
        File.Exists(path).Should().BeTrue($"{path} must exist");

        var config = new ConfigurationBuilder().AddJsonFile(path, optional: false).Build();
        config
            .GetValue<bool>("IdEncryption:AllowLegacyPlaintextStringFallback", defaultValue: true)
            .Should()
            .BeFalse();
        config.GetValue<int>("Verification:PasswordResetExpirationMinutes").Should().Be(10);
        config["Tenancy:VerificationPrefix"].Should().Be("_scripe-verify");
        config["Tenancy:TokenPrefix"].Should().Be("nxr_");
        config["DataProtection:ApplicationName"].Should().Be("SCRIPE.Identity");
        config["DataProtection:RedisKey"].Should().Be("dataprotection:keys");
        config.GetValue<int>("DataProtection:DefaultKeyLifetimeDays").Should().Be(90);
    }

    [Fact]
    public void TrackedEnvExample_ContainsFailClosedEncryptionTenancyVerificationAndDataProtectionDefaults()
    {
        var envExamplePath = Path.Combine(
            ResolveBackendRoot(),
            "src",
            "Host",
            "API",
            ".env.example"
        );
        var text = File.ReadAllText(envExamplePath);

        text.Should().Contain("IdEncryption__AllowLegacyPlaintextStringFallback=false");
        text.Should().Contain("Tenancy__VerificationPrefix=_scripe-verify");
        text.Should().Contain("Tenancy__TokenPrefix=nxr_");
        text.Should().Contain("Verification__PasswordResetExpirationMinutes=10");
        text.Should().Contain("DataProtection__ApplicationName=SCRIPE.Identity");
        text.Should().Contain("DataProtection__RedisKey=dataprotection:keys");
        text.Should().Contain("DataProtection__DefaultKeyLifetimeDays=90");
    }

    private static string ResolveBackendRoot(
        [System.Runtime.CompilerServices.CallerFilePath] string callerFile = ""
    )
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(callerFile) })
        {
            if (string.IsNullOrEmpty(start))
            {
                continue;
            }

            var dir = new DirectoryInfo(start);
            while (
                dir is not null
                && !File.Exists(Path.Combine(dir.FullName, "SCRIPE.sln"))
                && !Directory.Exists(Path.Combine(dir.FullName, "src", "Host", "API"))
            )
            {
                dir = dir.Parent;
            }

            if (dir is not null)
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("SCRIPE-Backend root directory must be resolvable.");
    }
}
