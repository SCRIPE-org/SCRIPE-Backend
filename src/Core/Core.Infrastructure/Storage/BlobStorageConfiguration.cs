using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Storage;

/// <summary>
/// DI configuration for blob storage.
/// Reads BlobStorage.Provider from config and registers the appropriate implementation.
/// </summary>
public static class BlobStorageConfiguration
{
    public static IServiceCollection AddBlobStorage(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var section = configuration.GetSection(BlobStorageSettings.SectionName);
        services.Configure<BlobStorageSettings>(section);

        var settings = section.Get<BlobStorageSettings>() ?? new BlobStorageSettings();

        switch (settings.Provider.ToLowerInvariant())
        {
            case "azureblob":
            case "azure":
                services.AddSingleton<IBlobStorage, AzureBlobStorage>();
                break;

            case "awss3":
            case "aws":
            case "s3":
            case "cloudflare":
            case "r2":
                services.AddSingleton<IBlobStorage, AwsS3BlobStorage>();
                break;

            case "minio":
                services.AddSingleton<IBlobStorage, MinIOBlobStorage>();
                break;

            case "local":
            default:
                services.AddSingleton<IBlobStorage, LocalBlobStorage>();
                break;
        }

        return services;
    }
}
