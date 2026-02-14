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
    /// Modules can run independently as separate services.
    /// Events go through message broker, databases can be isolated, gateway routes requests.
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
    /// Get the resolved architecture mode
    /// </summary>
    public ArchitectureMode GetMode()
    {
        if (Enum.TryParse<ArchitectureMode>(Mode, true, out var mode))
            return mode;
        return ArchitectureMode.Monolith;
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
