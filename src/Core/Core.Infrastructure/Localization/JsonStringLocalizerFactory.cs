using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Localization;

/// <summary>
/// Factory that creates JsonStringLocalizer instances for different resource scopes.
///
/// Resolution strategy:
/// 1. For a specific type: looks for resources in the type's assembly location
/// 2. For a named resource: looks for resources in the configured path
///
/// Each module can have its own JSON files, and shared resources serve as fallback.
/// </summary>
public sealed class JsonStringLocalizerFactory : IStringLocalizerFactory
{
    private readonly IMemoryCache _cache;
    private readonly JsonLocalizationOptions _options;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<JsonStringLocalizerFactory> _logger;
    private readonly string _applicationBasePath;
    private readonly ConcurrentDictionary<string, string> _pathCache = new();

    public JsonStringLocalizerFactory(
        IMemoryCache cache,
        IOptions<JsonLocalizationOptions> options,
        ILoggerFactory loggerFactory,
        ILogger<JsonStringLocalizerFactory> logger,
        IWebHostEnvironmentAccessor environmentAccessor
    )
    {
        _cache = cache;
        _options = options.Value;
        _loggerFactory = loggerFactory;
        _logger = logger;
        _applicationBasePath = environmentAccessor.ContentRootPath;
    }

    public IStringLocalizer Create(Type resourceSource)
    {
        // Resolve the resource path from the type's assembly
        var assemblyName = resourceSource.Assembly.GetName().Name ?? "Core.Application";
        var resourceName = resourceSource.Name;

        return CreateLocalizer(assemblyName, resourceName);
    }

    public IStringLocalizer Create(string baseName, string location)
    {
        return CreateLocalizer(location, baseName);
    }

    /// <summary>
    /// Create a localizer for the "shared" resources (Core.Application/Resources/shared/).
    /// Used by ScripeLocalizer for common keys like "validation.required", "entity.notFound".
    /// </summary>
    public IStringLocalizer CreateSharedLocalizer()
    {
        var sharedPath = FindResourcePath("Core.Application");
        return new JsonStringLocalizer(
            _cache,
            sharedPath,
            "shared",
            _options,
            _loggerFactory.CreateLogger<JsonStringLocalizer>()
        );
    }

    /// <summary>
    /// Create a localizer for a specific module (e.g. "Identity.Application/Resources/").
    /// </summary>
    public IStringLocalizer CreateModuleLocalizer(string moduleAssemblyName)
    {
        var modulePath = FindResourcePath(moduleAssemblyName);
        return new JsonStringLocalizer(
            _cache,
            modulePath,
            moduleAssemblyName,
            _options,
            _loggerFactory.CreateLogger<JsonStringLocalizer>()
        );
    }

    private IStringLocalizer CreateLocalizer(string assemblyName, string resourceName)
    {
        var resourcePath = FindResourcePath(assemblyName);
        return new JsonStringLocalizer(
            _cache,
            resourcePath,
            resourceName,
            _options,
            _loggerFactory.CreateLogger<JsonStringLocalizer>()
        );
    }

    /// <summary>
    /// Find the Resources directory for a given assembly.
    /// </summary>
    private string FindResourcePath(string assemblyName)
    {
        return _pathCache.GetOrAdd(assemblyName, ResolveResourcePath);
    }

    /// <summary>
    /// Resolve the Resources directory path using a three-tier strategy.
    /// </summary>
    private string ResolveResourcePath(string assemblyName)
    {
        var triedPaths = new List<string>();

        // Tier 1: AppContext.BaseDirectory (build output / published)
        // This is the primary target where Directory.Build.targets copies the resources.
        var tier1Path = Path.Combine(
            AppContext.BaseDirectory,
            assemblyName,
            _options.ResourcesPath
        );
        triedPaths.Add(tier1Path);
        if (Directory.Exists(tier1Path))
        {
            _logger.LogInformation(
                "Resolved localization resources for '{AssemblyName}' at Tier 1 path: {Path}",
                assemblyName,
                tier1Path
            );
            return tier1Path;
        }

        // Tier 2: Source tree search (development/hot-reload mode)
        var srcDir = Path.GetFullPath(Path.Combine(_applicationBasePath, "..", ".."));
        if (Directory.Exists(srcDir))
        {
            // Tier 2a: Check in src/Core/
            var corePath = Path.Combine(srcDir, "Core", assemblyName, _options.ResourcesPath);
            triedPaths.Add(corePath);
            if (Directory.Exists(corePath))
            {
                _logger.LogInformation(
                    "Resolved localization resources for '{AssemblyName}' at Tier 2 (Core) path: {Path}",
                    assemblyName,
                    corePath
                );
                return corePath;
            }

            // Tier 2b: Check in src/Modules/ dynamically scanning all modules
            var modulesDir = Path.Combine(srcDir, "Modules");
            if (Directory.Exists(modulesDir))
            {
                foreach (var moduleDir in Directory.GetDirectories(modulesDir))
                {
                    var modulePath = Path.Combine(moduleDir, assemblyName, _options.ResourcesPath);
                    triedPaths.Add(modulePath);
                    if (Directory.Exists(modulePath))
                    {
                        _logger.LogInformation(
                            "Resolved localization resources for '{AssemblyName}' at Tier 2 (Module: {ModuleName}) path: {Path}",
                            assemblyName,
                            Path.GetFileName(moduleDir),
                            modulePath
                        );
                        return modulePath;
                    }
                }
            }

            // Tier 2c: Fallback check in src/ directly
            var directPath = Path.Combine(srcDir, assemblyName, _options.ResourcesPath);
            triedPaths.Add(directPath);
            if (Directory.Exists(directPath))
            {
                _logger.LogInformation(
                    "Resolved localization resources for '{AssemblyName}' at Tier 2 (Direct) path: {Path}",
                    assemblyName,
                    directPath
                );
                return directPath;
            }
        }

        // Tier 3: Fallback with warning log
        var triedPathsStr = string.Join(Environment.NewLine + "  - ", triedPaths);
        _logger.LogWarning(
            "Failed to resolve localization resources for '{AssemblyName}'. Tried paths:{NewLine}  - {TriedPaths}",
            assemblyName,
            Environment.NewLine,
            triedPathsStr
        );

        return tier1Path;
    }
}

/// <summary>
/// Helper interface to access the web host environment's content root path.
/// Avoids directly depending on IWebHostEnvironment in the factory.
/// </summary>
public interface IWebHostEnvironmentAccessor
{
    string ContentRootPath { get; }
}

/// <summary>
/// Default implementation using IWebHostEnvironment.
/// </summary>
public sealed class WebHostEnvironmentAccessor : IWebHostEnvironmentAccessor
{
    public string ContentRootPath { get; }

    public WebHostEnvironmentAccessor(Microsoft.AspNetCore.Hosting.IWebHostEnvironment env)
    {
        ContentRootPath = env.ContentRootPath;
    }
}
