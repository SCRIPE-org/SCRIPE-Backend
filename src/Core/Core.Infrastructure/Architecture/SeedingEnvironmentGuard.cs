using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Fail-closed environment guard for development/UAT seeding and destructive seeding operations.
/// Ensures development datasets, demo tenants, and test credentials can never execute in Production
/// or unauthorized environments, regardless of configuration flags or CLI arguments.
/// </summary>
public static class SeedingEnvironmentGuard
{
    private static readonly HashSet<string> AllowedDevSeedingEnvironments = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "Development",
        "Local",
        "UAT",
        "Testing",
    };

    /// <summary>
    /// Validates that development data seeding is permitted in the current host environment.
    /// Fails closed if any environment signal indicates Production/Prod, or if the active
    /// environment is not in the explicit non-production allowlist.
    /// </summary>
    public static void EnsureDevSeedingAllowed(
        IHostEnvironment? hostEnvironment,
        IConfiguration? configuration
    )
    {
        var signals = new[]
        {
            hostEnvironment?.EnvironmentName,
            configuration?["ASPNETCORE_ENVIRONMENT"],
            configuration?["DOTNET_ENVIRONMENT"],
            configuration?["ENVIRONMENT"],
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"),
            Environment.GetEnvironmentVariable("ENVIRONMENT"),
        };

        if (hostEnvironment?.IsProduction() == true || signals.Any(IsProductionName))
        {
            throw new InvalidOperationException(
                "SECURITY VIOLATION: Development data seeding is strictly forbidden in Production environments."
            );
        }

        var nonEmptySignals = signals
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!.Trim())
            .ToList();

        if (nonEmptySignals.Count == 0)
        {
            throw new InvalidOperationException(
                $"Development data seeding is only permitted in authorized non-production environments "
                    + $"({string.Join(", ", AllowedDevSeedingEnvironments)}). "
                    + "Current environment: '<unset>'."
            );
        }

        var disallowedSignal = nonEmptySignals.FirstOrDefault(s =>
            !AllowedDevSeedingEnvironments.Contains(s)
        );
        if (disallowedSignal is not null)
        {
            throw new InvalidOperationException(
                $"Development data seeding is only permitted in authorized non-production environments "
                    + $"({string.Join(", ", AllowedDevSeedingEnvironments)}). "
                    + $"Current environment signal '{disallowedSignal}' is not authorized."
            );
        }
    }

    /// <summary>
    /// Ensures Production environments fail closed immediately if any non-production seeding flag
    /// (such as <c>SeedDatabase:SeedDevData</c>, <c>SeedDatabase:IncludeDevData</c>, or <c>--seed-dev</c>) is present.
    /// </summary>
    public static void EnsureNoForbiddenFlagsInProduction(
        IHostEnvironment? hostEnvironment,
        IConfiguration? configuration,
        string[] args
    )
    {
        var devRequested =
            Array.Exists(
                args,
                arg =>
                    arg.Equals("--seed-dev", StringComparison.OrdinalIgnoreCase)
                    || arg.StartsWith("--seed-dev=", StringComparison.OrdinalIgnoreCase)
                    || arg.Equals("--seed-uat-academy", StringComparison.OrdinalIgnoreCase)
            )
            || configuration?.GetValue<bool>("SeedDatabase:SeedDevData", false) == true
            || configuration?.GetValue<bool>("SeedDatabase:IncludeDevData", false) == true;

        if (devRequested)
        {
            EnsureDevSeedingAllowed(hostEnvironment, configuration);
        }

        var resetRequested = Array.Exists(
            args,
            arg => arg.Equals("--seed-reset", StringComparison.OrdinalIgnoreCase)
        );
        if (resetRequested)
        {
            EnsureDevSeedingAllowed(hostEnvironment, configuration);
            throw new InvalidOperationException(
                "The '--seed-reset' flag is not supported by the backend host. Use 'scripe db reset' or 'scripe db reseed' in an authorized non-production environment."
            );
        }
    }

    private static bool IsProductionName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        return trimmed.Equals("Production", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Prod", StringComparison.OrdinalIgnoreCase);
    }
}
