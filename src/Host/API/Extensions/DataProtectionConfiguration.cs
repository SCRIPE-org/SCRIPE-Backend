using Core.Application.Settings;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using StackExchange.Redis;

namespace API.Extensions;

/// <summary>
/// Configures persistent, AES-256-GCM encrypted ASP.NET Core Data Protection key-ring storage.
/// </summary>
public static class DataProtectionConfiguration
{
    private const int MinimumLifetimeDays = 7;
    private const int MaximumLifetimeDays = 365;

    /// <summary>
    /// Registers shared Data Protection services, Redis or filesystem key-ring persistence, and fail-closed
    /// startup validation outside Development and Testing environments.
    /// </summary>
    public static IServiceCollection AddScripeDataProtection(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var settings = new DataProtectionSettings();
        configuration.GetSection(DataProtectionSettings.SectionName).Bind(settings);
        services.Configure<DataProtectionSettings>(
            configuration.GetSection(DataProtectionSettings.SectionName)
        );

        var allowNonProductionDefaults =
            environment.IsDevelopment() || environment.IsEnvironment("Testing");
        var fallbackKey = configuration[$"{IdEncryptionOptions.SectionName}:Key"];
        var keyMaterial = DataProtectionKeyMaterial.Create(
            settings,
            fallbackKey,
            allowNonProductionDefaults
        );

        var cacheMode = configuration[$"{CacheSettings.SectionName}:Mode"];
        var isRedisCache = string.Equals(cacheMode, "Redis", StringComparison.OrdinalIgnoreCase);
        var hasKeyDirectory = !string.IsNullOrWhiteSpace(settings.KeyDirectory);

        if (!allowNonProductionDefaults && !isRedisCache && !hasKeyDirectory)
        {
            throw new InvalidOperationException(
                "DataProtection requires Cache:Mode=Redis or DataProtection:KeyDirectory outside Development and Testing environments."
            );
        }

        services.AddSingleton(keyMaterial);

        var lifetimeDays = Math.Clamp(
            settings.DefaultKeyLifetimeDays,
            MinimumLifetimeDays,
            MaximumLifetimeDays
        );
        services
            .AddDataProtection()
            .SetApplicationName(keyMaterial.ApplicationName)
            .SetDefaultKeyLifetime(TimeSpan.FromDays(lifetimeDays));

        services
            .AddOptions<KeyManagementOptions>()
            .Configure<IServiceProvider>(
                (options, sp) =>
                {
                    options.XmlEncryptor = new AuthenticatedXmlEncryptor(
                        sp.GetRequiredService<DataProtectionKeyMaterial>()
                    );

                    if (isRedisCache)
                    {
                        var redis = sp.GetRequiredService<IConnectionMultiplexer>();
                        var instanceName = configuration[
                            $"{CacheSettings.SectionName}:InstanceName"
                        ];
                        var fullKey = RedisDataProtectionXmlRepository.BuildRedisKey(
                            instanceName,
                            settings.RedisKey
                        );
                        var logger = sp.GetService<ILogger<RedisDataProtectionXmlRepository>>();
                        options.XmlRepository = new RedisDataProtectionXmlRepository(
                            redis,
                            fullKey,
                            logger
                        );
                        return;
                    }

                    if (hasKeyDirectory)
                    {
                        var directory = new DirectoryInfo(settings.KeyDirectory!.Trim());
                        directory.Create();
                        var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
                        options.XmlRepository = new FileSystemXmlRepository(
                            directory,
                            loggerFactory
                        );
                    }
                }
            );

        return services;
    }
}
