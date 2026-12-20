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
        var services = ResolveRoleServices(moduleName, configuration);
        return services.Count > 1 ? ArchitectureMode.ServerRole : ArchitectureMode.Microservice;
    }

    /// <summary>Use the same service composition for role classification and host registration.</summary>
    public static IReadOnlySet<string> ResolveRoleServices(
        string rawName,
        IConfiguration configuration
    )
    {
        var services = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(rawName))
            return services;

        // Get configured list of active services under ServerRoles config
        var servicesSection = configuration.GetSection(
            $"Architecture:ServerRoles:{rawName}:Services"
        );
        if (servicesSection.Exists())
        {
            services.UnionWith(servicesSection.GetChildren().Select(s => s.Value!));
            if (services.Contains("Academy") && !services.Contains("SportsCore"))
            {
                services.Add("SportsCore");
            }
            if (services.Contains("Hrms") && !services.Contains("DataTransfer"))
            {
                services.Add("DataTransfer");
            }
        }
        else
        {
            // Fallback for default roles or missing config key
            services.Add(rawName);
            if (
                rawName.Equals("Identity", StringComparison.OrdinalIgnoreCase)
                || rawName.Equals("Auth", StringComparison.OrdinalIgnoreCase)
            )
            {
                // Identity and Auth roles default to loading Identity, Entitlements,
                // CustomFields, and Media -- Identity's role/group-permission handlers require
                // CustomFields' ICustomFieldRequiredFieldsQuery (field-level security guard), see the
                // Identity/CustomFields DI guard in RegisterModules.
                services.Add("Identity");
                services.Add("Entitlements");
                services.Add("CustomFields");
                // Pulling in CustomFields pulls in its own required dependency: FileValueTypeHandler
                // and ImageValueTypeHandler require Media's IMediaFileOwnershipReader (the File/Image
                // owner-pair fence), see the CustomFields/Media DI guard in RegisterModules.
                services.Add("Media");
            }
            else if (rawName.Equals("CustomFields", StringComparison.OrdinalIgnoreCase))
            {
                // CustomFields' handlers require Identity's IFieldRestrictionQuery (the other
                // half of the same field-level security guard).
                services.Add("Identity");
                // FileValueTypeHandler/ImageValueTypeHandler require Media's IMediaFileOwnershipReader
                // (the File/Image owner-pair fence).
                services.Add("Media");
            }
            else if (rawName.Equals("Hrms", StringComparison.OrdinalIgnoreCase))
            {
                // Hrms attendance CSV preview/import bridge dispatches DataTransfer commands.
                services.Add("DataTransfer");
            }
            else if (rawName.Equals("Venue", StringComparison.OrdinalIgnoreCase))
            {
                // CreateBookingDraftCommandHandler requires PartyKernel's IPartyReader.
                services.Add("PartyKernel");
                // CreateVenueProfileCommandHandler requires OrganizationCore's ISiteReader.
                services.Add("OrganizationCore");
            }
            else if (rawName.Equals("Academy", StringComparison.OrdinalIgnoreCase))
            {
                // Academy requires SportsCore's ISportsCoreContract, PartyKernel, and OrganizationCore.
                services.Add("SportsCore");
                services.Add("PartyKernel");
                services.Add("OrganizationCore");
            }
            else if (
                rawName.Equals("CatalogPricing", StringComparison.OrdinalIgnoreCase)
                || rawName.Equals("Finance", StringComparison.OrdinalIgnoreCase)
            )
            {
                // Both CatalogPricing and Finance rely on PartyKernel (IPartyReader) and
                // OrganizationCore (IBranchReader/ISiteReader/IDepartmentReader) as horizontal
                // foundations, with zero dependency on Venue or peer commercial modules.
                services.Add("PartyKernel");
                services.Add("OrganizationCore");
            }
        }
        return services;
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
