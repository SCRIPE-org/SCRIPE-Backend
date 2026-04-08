namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Defines the required metadata for a plugin to be installed.
/// </summary>
public interface IPluginManifest
{
    /// <summary>Unique plugin identifier (e.g., "nexora.slack-notifier").</summary>
    string PluginId { get; }

    /// <summary>Human-readable name.</summary>
    string Name { get; }

    /// <summary>Semantic version.</summary>
    string Version { get; }

    /// <summary>Author or organization.</summary>
    string Author { get; }

    /// <summary>Description of the plugin's purpose.</summary>
    string Description { get; }

    /// <summary>Extension points this plugin hooks into.</summary>
    IReadOnlyList<string> ExtensionPoints { get; }

    /// <summary>Domain events this plugin subscribes to.</summary>
    IReadOnlyList<string> SubscribedEvents { get; }

    /// <summary>Permissions the plugin requires.</summary>
    IReadOnlyList<string> RequiredPermissions { get; }

    /// <summary>Configuration schema for the plugin (JSON Schema).</summary>
    string ConfigSchemaJson { get; }

    /// <summary>Icon URL for display in marketplace/admin.</summary>
    string? IconUrl { get; }

    /// <summary>Minimum platform version required.</summary>
    string? MinPlatformVersion { get; }
}

/// <summary>
/// Default implementation of IPluginManifest deserialized from JSON.
/// </summary>
public record PluginManifestDto : IPluginManifest
{
    public string PluginId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Version { get; init; } = "1.0.0";
    public string Author { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> ExtensionPoints { get; init; } = [];
    public IReadOnlyList<string> SubscribedEvents { get; init; } = [];
    public IReadOnlyList<string> RequiredPermissions { get; init; } = [];
    public string ConfigSchemaJson { get; init; } = "{}";
    public string? IconUrl { get; init; }
    public string? MinPlatformVersion { get; init; }
}
