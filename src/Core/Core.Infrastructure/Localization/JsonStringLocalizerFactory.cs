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
    private readonly string _applicationBasePath;

    public JsonStringLocalizerFactory(
        IMemoryCache cache,
        IOptions<JsonLocalizationOptions> options,
        ILoggerFactory loggerFactory,
        IWebHostEnvironmentAccessor environmentAccessor
    )
    {
        _cache = cache;
        _options = options.Value;
        _loggerFactory = loggerFactory;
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
    /// Searches the source tree: src/{Layer}/{AssemblyName}/Resources/
    /// </summary>
    private string FindResourcePath(string assemblyName)
    {
        // Walk up from content root to find the src directory
        var searchBase = _applicationBasePath;

        // Navigate from Host/API to src root
        var srcDir = Path.GetFullPath(Path.Combine(searchBase, "..", ".."));
        if (!Directory.Exists(srcDir))
            srcDir = searchBase;

        // Search for the assembly's Resources directory
        string[] searchPaths =
        [
            Path.Combine(srcDir, "Core", assemblyName, _options.ResourcesPath),
            Path.Combine(srcDir, "Modules", "Identity", assemblyName, _options.ResourcesPath),
            Path.Combine(srcDir, assemblyName, _options.ResourcesPath),
        ];

        foreach (var path in searchPaths)
        {
            if (Directory.Exists(path))
                return path;
        }

        // Fallback: return the first search path (will log "not found" when accessed)
        return searchPaths[0];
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
