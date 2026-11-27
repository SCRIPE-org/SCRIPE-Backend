using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Shared environment detection, configuration precedence, email validation, and fail-closed
/// bootstrap credential policy for startup identity seeders.
/// </summary>
internal static class BootstrapCredentialPolicy
{
    private const int MinProductionBootstrapPasswordLength = 12;

    internal static bool IsDevelopment(
        IHostEnvironment? hostEnvironment,
        IConfiguration? configuration
    )
    {
        if (hostEnvironment?.IsDevelopment() == true)
        {
            return true;
        }

        var explicitEnv = ResolveFirstNonWhiteSpace(
            hostEnvironment?.EnvironmentName,
            configuration?["ASPNETCORE_ENVIRONMENT"],
            configuration?["DOTNET_ENVIRONMENT"]
        );

        if (explicitEnv is not null)
        {
            return string.Equals(
                explicitEnv,
                Environments.Development,
                StringComparison.OrdinalIgnoreCase
            );
        }

        var processEnv = ResolveFirstNonWhiteSpace(
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
        );

        return string.Equals(
            processEnv,
            Environments.Development,
            StringComparison.OrdinalIgnoreCase
        );
    }

    internal static string? ResolveSetting(
        IConfiguration? configuration,
        string envVarKey,
        string configKey
    ) =>
        ResolveFirstNonWhiteSpace(
            Environment.GetEnvironmentVariable(envVarKey),
            configuration?[envVarKey],
            configuration?[configKey]
        );

    internal static (string Password, bool MustChangePassword) ResolveBootstrapPassword(
        IConfiguration? configuration,
        IHostEnvironment? hostEnvironment,
        string envVarKey,
        string configKey,
        string accountLabel
    )
    {
        var isDevelopment = IsDevelopment(hostEnvironment, configuration);
        var configuredPassword = ResolveSetting(configuration, envVarKey, configKey);

        if (string.IsNullOrWhiteSpace(configuredPassword))
        {
            if (!isDevelopment)
            {
                throw new InvalidOperationException(
                    $"Initial {accountLabel} credentials must be configured via environment variable '{envVarKey}' or '{configKey}' when seeding a fresh production environment. All non-Development environments (including Staging and UAT) fail closed."
                );
            }

            return (DevSeedConstants.DefaultPassword, true);
        }

        if (!isDevelopment)
        {
            ValidateBootstrapPasswordComplexity(configuredPassword, accountLabel);
        }

        return (configuredPassword, !isDevelopment);
    }

    internal static void ValidateBootstrapPasswordComplexity(string password, string accountLabel)
    {
        var hasMinLength = password.Length >= MinProductionBootstrapPasswordLength;
        var hasUpper = password.Any(char.IsUpper);
        var hasLower = password.Any(char.IsLower);
        var hasDigit = password.Any(char.IsDigit);
        var hasSpecial = password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));

        if (!hasMinLength || !hasUpper || !hasLower || !hasDigit || !hasSpecial)
        {
            throw new InvalidOperationException(
                $"Initial {accountLabel} bootstrap password does not meet non-Development complexity requirements "
                    + $"(minimum {MinProductionBootstrapPasswordLength} characters including uppercase, lowercase, digit, and special character)."
            );
        }

        if (Identity.Infrastructure.Services.BreachedPasswordChecker.IsBreached(password))
        {
            throw new InvalidOperationException(
                $"Initial {accountLabel} bootstrap password appears on the breached or common password denylist and cannot be used in non-Development environments."
            );
        }
    }

    internal static string NormalizeAndValidateEmail(string rawEmail, string settingDescription)
    {
        var email = rawEmail.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || email.Any(char.IsWhiteSpace))
        {
            throw new InvalidOperationException(
                $"Invalid email configured for {settingDescription}."
            );
        }

        var atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex != email.LastIndexOf('@'))
        {
            throw new InvalidOperationException(
                $"Invalid email configured for {settingDescription}."
            );
        }

        var domain = email[(atIndex + 1)..];
        var dotIndex = domain.IndexOf('.');
        if (
            domain.Length < 3
            || dotIndex <= 0
            || dotIndex >= domain.Length - 1
            || domain.StartsWith('.')
            || domain.EndsWith('.')
        )
        {
            throw new InvalidOperationException(
                $"Invalid email domain configured for {settingDescription}."
            );
        }

        return email;
    }

    private static string? ResolveFirstNonWhiteSpace(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
