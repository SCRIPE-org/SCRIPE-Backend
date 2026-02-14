namespace Core.Infrastructure.Localization;

/// <summary>
/// Configuration options for NEXORA's JSON-based localization engine.
/// </summary>
public sealed class JsonLocalizationOptions
{
    /// <summary>
    /// The default culture to use when no culture is specified or found.
    /// Default: "en"
    /// </summary>
    public string DefaultCulture { get; set; } = "en";

    /// <summary>
    /// The cultures supported by the application.
    /// Default: ["en", "ar"]
    /// </summary>
    public string[] SupportedCultures { get; set; } = ["en", "ar"];

    /// <summary>
    /// The name of the directory containing JSON resource files, relative to each project root.
    /// Default: "Resources"
    /// </summary>
    public string ResourcesPath { get; set; } = "Resources";

    /// <summary>
    /// Whether to enable hot-reload of JSON files via FileSystemWatcher.
    /// When enabled, changes to JSON files invalidate the cache without restarting the app.
    /// Default: true
    /// </summary>
    public bool EnableHotReload { get; set; } = true;

    /// <summary>
    /// What to return when a localization key is not found.
    /// ReturnKey: returns the key itself (safe, never crashes).
    /// ThrowException: throws KeyNotFoundException (strict, useful for development).
    /// Default: ReturnKey
    /// </summary>
    public MissingKeyBehavior MissingKeyBehavior { get; set; } = MissingKeyBehavior.ReturnKey;

    /// <summary>
    /// Whether to fall back to the parent culture (e.g. ar-SA → ar → en).
    /// Default: true
    /// </summary>
    public bool FallbackToParentCulture { get; set; } = true;
}

/// <summary>
/// Behavior when a localization key is not found.
/// </summary>
public enum MissingKeyBehavior
{
    /// <summary>Return the key itself (safe, never crashes)</summary>
    ReturnKey,

    /// <summary>Throw KeyNotFoundException (strict, for development)</summary>
    ThrowException,
}
