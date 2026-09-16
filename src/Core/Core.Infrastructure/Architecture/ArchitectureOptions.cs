using Microsoft.Extensions.Configuration;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Architecture deployment mode
/// </summary>
public enum ArchitectureMode
{
    /// <summary>
    /// All modules run in a single process. Default.
    /// Events are in-process, database is shared, no gateway needed.
    /// </summary>
    Monolith,

    /// <summary>
    /// A composed server role loading selected module services and exposing selected controllers.
    /// Used for scaling specific groups of services together.
    /// </summary>
    ServerRole,

    /// <summary>
    /// Gateway process exposing no business controllers and routing traffic to downstream services.
    /// </summary>
    Gateway,

    /// <summary>
    /// Modules run independently as separate services (one module per process).
    /// Events go through message broker, databases are isolated.
    /// </summary>
    Microservice,
}

/// <summary>
/// Configuration for architecture deployment mode.
/// Controls how modules communicate, store data, and get discovered.
/// </summary>
public class ArchitectureOptions
{
    public const string SectionName = "Architecture";

    /// <summary>
    /// Deployment mode: "Monolith" (default) or "Microservice"
    /// </summary>
    public string Mode { get; set; } = nameof(ArchitectureMode.Monolith);

    /// <summary>
    /// Get the resolved architecture mode from configuration (Monolith or Microservice)
    /// </summary>
    public ArchitectureMode GetMode()
    {
        if (Enum.TryParse<ArchitectureMode>(Mode, true, out var mode))
            return mode;
        return ArchitectureMode.Monolith;
    }

    /// <summary>
    /// Resolves the true effective runtime mode of the current process using configuration and environment variables.
    /// </summary>
    public ArchitectureMode GetEffectiveMode(IConfiguration configuration)
    {
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");

        if (string.IsNullOrEmpty(moduleName))
        {
            return ArchitectureMode.Monolith;
        }

        if (string.Equals(moduleName, "Gateway", StringComparison.OrdinalIgnoreCase))
        {
            return ArchitectureMode.Gateway;
        }

        // If Mode is set to Monolith in appsettings but MODULE_NAME is set, it behaves as a ServerRole
        var mode = GetMode();
        if (mode == ArchitectureMode.Monolith)
        {
            return ArchitectureMode.ServerRole;
        }

        // Under Microservice mode, check if the role is composite (loads multiple services)
        var services = new List<string>();
        var servicesSection = configuration.GetSection($"Architecture:ServerRoles:{moduleName}:Services");
        if (servicesSection.Exists())
        {
            services.AddRange(servicesSection.GetChildren().Select(s => s.Value!));
        }
        else
        {
            // Default fallback -- kept in sync with DynamicModuleName's fallback in
            // API.Extensions.ModuleRegistration, which is the source of truth for what
            // actually registers. This copy only affects Monolith/ServerRole/Microservice
            // classification below, but a mismatch here would misreport a composite role
            // (e.g. CustomFields alone, which also pulls in Identity) as Microservice.
            if (string.Equals(moduleName, "Identity", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(moduleName, "Auth", StringComparison.OrdinalIgnoreCase))
            {
                services.Add("Identity");
                services.Add("Entitlements");
                services.Add("CustomFields");
            }
            else if (string.Equals(moduleName, "CustomFields", StringComparison.OrdinalIgnoreCase))
            {
                services.Add("CustomFields");
                services.Add("Identity");
            }
            else if (string.Equals(moduleName, "ResourceSchedulingBooking", StringComparison.OrdinalIgnoreCase))
            {
                services.Add("ResourceSchedulingBooking");
                services.Add("PartyKernel");
            }
            else if (string.Equals(moduleName, "FacilityOperations", StringComparison.OrdinalIgnoreCase))
            {
                services.Add("FacilityOperations");
                services.Add("OrganizationCore");
            }
            else
            {
                services.Add(moduleName);
            }
        }

        return services.Count > 1 ? ArchitectureMode.ServerRole : ArchitectureMode.Microservice;
    }

    /// <summary>
    /// True when running as a monolith (all modules in-process)
    /// </summary>
    public bool IsMonolith => GetMode() == ArchitectureMode.Monolith;

    /// <summary>
    /// True when running as microservices (modules may be remote)
    /// </summary>
    public bool IsMicroservice => GetMode() == ArchitectureMode.Microservice;
}

