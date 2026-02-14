using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Core.Infrastructure.Localization;

/// <summary>
/// Extension methods for registering NEXORA's JSON-based localization services.
///
/// Usage in Program.cs:
///   builder.Services.AddNexoraLocalization();
///   // or with custom options:
///   builder.Services.AddNexoraLocalization(options => {
///       options.DefaultCulture = "en";
///       options.SupportedCultures = ["en", "ar", "fr"];
///       options.EnableHotReload = true;
///   });
/// </summary>
public static class LocalizationServiceCollectionExtensions
{
    /// <summary>
    /// Register NEXORA's JSON-based localization engine with default options.
    /// Replaces the default .resx-based localization with JSON files.
    /// </summary>
    public static IServiceCollection AddNexoraLocalization(this IServiceCollection services)
    {
        return services.AddNexoraLocalization(_ => { });
    }

    /// <summary>
    /// Register NEXORA's JSON-based localization engine with custom options.
    /// </summary>
    public static IServiceCollection AddNexoraLocalization(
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

        // Register ILocalizer (the high-level NEXORA API)
        services.AddScoped<ILocalizer>(sp =>
        {
            var factory = sp.GetRequiredService<JsonStringLocalizerFactory>();
            var sharedLocalizer = factory.CreateSharedLocalizer();
            return new NexoraLocalizer(sharedLocalizer);
        });

        // Keep memory cache (needed for JsonStringLocalizer)
        services.AddMemoryCache();

        return services;
    }
}
