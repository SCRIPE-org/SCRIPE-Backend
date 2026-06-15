using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Core.Application.Common;

namespace Core.Infrastructure.Localization;

/// <summary>
/// Custom IStringLocalizer backed by JSON files with in-memory caching and hot-reload.
///
/// Features:
/// - Reads nested JSON files and flattens keys with dot notation (e.g. "validation.required")
/// - Named placeholders: {field}, {min}, {max} instead of positional {0}, {1}
/// - IMemoryCache for zero-overhead repeated lookups
/// - FileSystemWatcher for hot-reload (change JSON → cache invalidates → no restart)
/// - Fallback chain: Module JSON → Shared JSON → Key itself
/// </summary>
public sealed class JsonStringLocalizer : IStringLocalizer, IDisposable
{
    private readonly IMemoryCache _cache;
    private readonly string _resourceBasePath;
    private readonly string _resourceName;
    private readonly JsonLocalizationOptions _options;
    private readonly ILogger<JsonStringLocalizer> _logger;
    private readonly string _cachePrefix;
    private readonly ConcurrentDictionary<string, FileSystemWatcher> _watchers = new();

    /// <summary>
    /// Cache key format: "{prefix}:locale:{culture}:{resourceName}"
    /// Prefix is configured via BrandingSettings.
    /// </summary>
    private string CacheKey(string culture) => $"{_cachePrefix}:locale:{culture}:{_resourceName}";

    public JsonStringLocalizer(
        IMemoryCache cache,
        string resourceBasePath,
        string resourceName,
        JsonLocalizationOptions options,
        ILogger<JsonStringLocalizer> logger
    )
    {
        _cache = cache;
        _resourceBasePath = resourceBasePath;
        _resourceName = resourceName;
        _options = options;
        _logger = logger;
        _cachePrefix = Observability.ScripeDiagnostics.MetricsPrefix;
    }

    public LocalizedString this[string name]
    {
        get
        {
            var value = GetString(name);
            return new LocalizedString(name, value ?? name, value == null);
        }
    }

    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var template = GetString(name) ?? name;
            var formatted = FormatWithArgs(template, arguments);
            return new LocalizedString(name, formatted, GetString(name) == null);
        }
    }

    /// <summary>
    /// Checks if a key exists in the localized resources for the current culture,
    /// without logging any warning or throwing exceptions.
    /// </summary>
    public bool ContainsKey(string key)
    {
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        // 1. Try current culture
        var resources = LoadResources(culture);
        if (resources.ContainsKey(key))
        {
            return true;
        }

        // 2. Try parent culture fallback
        if (_options.FallbackToParentCulture)
        {
            var parentCulture = CultureInfo.CurrentUICulture.Parent;
            while (parentCulture != CultureInfo.InvariantCulture)
            {
                var parentResources = LoadResources(parentCulture.TwoLetterISOLanguageName);
                if (parentResources.ContainsKey(key))
                {
                    return true;
                }
                parentCulture = parentCulture.Parent;
            }
        }

        // 3. Try default culture fallback
        if (culture != _options.DefaultCulture)
        {
            var defaultResources = LoadResources(_options.DefaultCulture);
            if (defaultResources.ContainsKey(key))
            {
                return true;
            }
        }

        return false;
    }

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var resources = LoadResources(culture);

        foreach (var kvp in resources)
        {
            yield return new LocalizedString(kvp.Key, kvp.Value, false);
        }

        if (includeParentCultures && culture != _options.DefaultCulture)
        {
            var defaultResources = LoadResources(_options.DefaultCulture);
            foreach (var kvp in defaultResources)
            {
                if (!resources.ContainsKey(kvp.Key))
                {
                    yield return new LocalizedString(kvp.Key, kvp.Value, false);
                }
            }
        }
    }

    /// <summary>
    /// Get a localized string for the current UI culture.
    /// Fallback chain: current culture → parent culture → default culture → null.
    /// </summary>
    private string? GetString(string key)
    {
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        // 1. Try current culture
        var resources = LoadResources(culture);
        if (resources.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            return value;
        }

        // 2. Try parent culture fallback (e.g. ar-SA → ar)
        if (_options.FallbackToParentCulture)
        {
            var parentCulture = CultureInfo.CurrentUICulture.Parent;
            while (parentCulture != CultureInfo.InvariantCulture)
            {
                var parentResources = LoadResources(parentCulture.TwoLetterISOLanguageName);
                if (
                    parentResources.TryGetValue(key, out var parentValue)
                    && !string.IsNullOrEmpty(parentValue)
                )
                {
                    return parentValue;
                }
                parentCulture = parentCulture.Parent;
            }
        }

        // 3. Try default culture (en)
        if (culture != _options.DefaultCulture)
        {
            var defaultResources = LoadResources(_options.DefaultCulture);
            if (
                defaultResources.TryGetValue(key, out var defaultValue)
                && !string.IsNullOrEmpty(defaultValue)
            )
            {
                return defaultValue;
            }
        }

        // 4. Key not found
        if (_options.MissingKeyBehavior == MissingKeyBehavior.ThrowException)
        {
            throw new KeyNotFoundException(
                $"Localization key '{key}' not found in '{_resourceName}' for culture '{culture}'."
            );
        }

        _logger.LogWarning(
            "Localization key '{Key}' not found in '{Resource}' for culture '{Culture}'",
            key,
            _resourceName,
            culture
        );
        return null;
    }

    /// <summary>
    /// Load and cache all key-value pairs from a JSON resource file.
    /// JSON is flattened from nested structure to dot-notation keys.
    /// </summary>
    private Dictionary<string, string> LoadResources(string culture)
    {
        var cacheKey = CacheKey(culture);

        return _cache.GetOrCreate(
            cacheKey,
            entry =>
            {
                entry.SlidingExpiration = TimeSpan.FromHours(1);
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);

                var filePath = GetResourceFilePath(culture);
                if (!File.Exists(filePath))
                {
                    _logger.LogDebug("Resource file not found: {FilePath}", filePath);
                    return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }

                try
                {
                    var json = File.ReadAllText(filePath);
                    var document = JsonDocument.Parse(json);
                    var flattened = new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    );
                    FlattenJson(document.RootElement, "", flattened);

                    // Setup hot-reload watcher
                    if (_options.EnableHotReload)
                    {
                        SetupFileWatcher(filePath, culture);
                    }

                    _logger.LogInformation(
                        "Loaded {Count} localization keys from {File}",
                        flattened.Count,
                        filePath
                    );
                    return flattened;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load localization file: {FilePath}", filePath);
                    return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
            }
        )!;
    }

    /// <summary>
    /// Resolve the file path for a culture's JSON resource.
    /// Searches for: {basePath}/{resourceName}/{culture}.json
    /// Fallback to: {basePath}/{culture}.json (for module resources without subfolder)
    /// </summary>
    private string GetResourceFilePath(string culture)
    {
        // Try {basePath}/{resourceName}/{culture}.json (e.g. Resources/shared/en.json)
        var nested = Path.Combine(_resourceBasePath, _resourceName, $"{culture}.json");
        if (File.Exists(nested))
            return nested;

        // Try {basePath}/{culture}.json (e.g. Resources/en.json for modules)
        var flat = Path.Combine(_resourceBasePath, $"{culture}.json");
        if (File.Exists(flat))
            return flat;

        return nested; // Return expected path even if not found (for logging)
    }

    /// <summary>
    /// Flatten a nested JSON object into dot-notation key-value pairs.
    /// { "validation": { "required": "{field} is required" } }
    /// → { "validation.required": "{field} is required" }
    /// </summary>
    private static void FlattenJson(
        JsonElement element,
        string prefix,
        Dictionary<string, string> result
    )
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var key = string.IsNullOrEmpty(prefix)
                        ? property.Name
                        : $"{prefix}.{property.Name}";
                    FlattenJson(property.Value, key, result);
                }
                break;

            case JsonValueKind.String:
                result[prefix] = element.GetString() ?? string.Empty;
                break;

            case JsonValueKind.Number:
                result[prefix] = element.GetRawText();
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
                result[prefix] = element.GetBoolean().ToString();
                break;
        }
    }

    /// <summary>
    /// Replace named placeholders in a template string.
    ///
    /// Supports two patterns:
    /// 1. Anonymous object: _l["key", new { field = "Name", min = 5 }]
    ///    Template "{field} must be at least {min} characters" → "Name must be at least 5 characters"
    ///
    /// 2. Positional fallback: _l["key", "arg0", "arg1"]
    ///    Template "{0} is required" → "arg0 is required"
    /// </summary>
    private static string FormatWithArgs(string template, object[] arguments)
    {
        if (arguments.Length == 0 || string.IsNullOrEmpty(template))
            return template;

        // Check if first argument is an anonymous object (named placeholders)
        var firstArg = arguments[0];
        var type = firstArg.GetType();

        if (type.IsClass && type != typeof(string) && !type.IsArray)
        {
            // Named placeholder replacement via reflection on anonymous types
            var result = template;
            foreach (var prop in type.GetProperties())
            {
                var placeholder = $"{{{prop.Name}}}";
                var value = prop.GetValue(firstArg)?.ToString() ?? string.Empty;
                result = result.Replace(placeholder, value, StringComparison.OrdinalIgnoreCase);
            }
            return result;
        }

        // Positional fallback: {0}, {1}, etc.
        try
        {
            return string.Format(template, arguments);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <summary>
    /// Setup a FileSystemWatcher to invalidate cache when JSON files change.
    /// This enables hot-reload: edit JSON → cache evicts → next request gets new values.
    /// </summary>
    private void SetupFileWatcher(string filePath, string culture)
    {
        var directory = Path.GetDirectoryName(filePath);
        var fileName = Path.GetFileName(filePath);

        if (directory == null || _watchers.ContainsKey(filePath))
            return;

        try
        {
            var watcher = new FileSystemWatcher(directory, fileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };

            watcher.Changed += (_, _) =>
            {
                // Small delay to avoid multiple events for single save
                Task.Delay(100)
                    .ContinueWith(_ =>
                    {
                        var cacheKey = CacheKey(culture);
                        _cache.Remove(cacheKey);
                        _logger.LogInformation(
                            "Localization cache invalidated for {Culture} due to file change",
                            culture
                        );
                    });
            };

            _watchers.TryAdd(filePath, watcher);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to setup FileSystemWatcher for {FilePath}. Hot-reload disabled for this file.",
                filePath
            );
        }
    }

    public void Dispose()
    {
        foreach (var watcher in _watchers.Values)
        {
            watcher.Dispose();
        }
        _watchers.Clear();
    }
}
