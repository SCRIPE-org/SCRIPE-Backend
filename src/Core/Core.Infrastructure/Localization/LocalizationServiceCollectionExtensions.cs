using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Core.Infrastructure.Localization;

/// <summary>
/// Extension methods for registering SCRIPE's JSON-based localization services.
///
/// Usage in Program.cs:
///   builder.Services.AddScripeLocalization();
///   // or with custom options:
///   builder.Services.AddScripeLocalization(options => {
///       options.DefaultCulture = "en";
///       options.SupportedCultures = ["en", "ar", "fr"];
///       options.EnableHotReload = true;
///   });
/// </summary>
public static class LocalizationServiceCollectionExtensions
{
    /// <summary>
    /// Register SCRIPE's JSON-based localization engine with default options.
    /// Replaces the default .resx-based localization with JSON files.
    /// </summary>
    public static IServiceCollection AddScripeLocalization(this IServiceCollection services)
    {
        return services.AddScripeLocalization(_ => { });
    }

    /// <summary>
    /// Register SCRIPE's JSON-based localization engine with custom options.
    /// </summary>
    public static IServiceCollection AddScripeLocalization(
        this IServiceCollection services,
        Action<JsonLocalizationOptions> configure
    )
    {
        // Register options
        services.Configure(configure);

        // Register the environment accessor
        services.AddSingleton<IWebHostEnvironmentAccessor, WebHostEnvironmentAccessor>();

        // Register JSON localizer factory (replaces default .resx factory)
        services.AddSingleton<JsonStringLocalizerFactory>();
        services.AddSingleton<IStringLocalizerFactory>(sp =>
            sp.GetRequiredService<JsonStringLocalizerFactory>()
        );

        // Register generic IStringLocalizer<T> support
        services.AddTransient(typeof(IStringLocalizer<>), typeof(StringLocalizer<>));

        // Register ILocalizer (the high-level SCRIPE API)
        services.AddScoped<ILocalizer>(sp =>
        {
            var factory = sp.GetRequiredService<JsonStringLocalizerFactory>();
            var sharedLocalizer = factory.CreateSharedLocalizer();
            return new ScripeLocalizer(factory, sharedLocalizer);
        });

        // Keep memory cache (needed for JsonStringLocalizer)
        services.AddMemoryCache();

        return services;
    }
}
