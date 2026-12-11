using System.Net.Sockets;
using System.Security.Authentication;
using Amazon.Runtime;
using Azure;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio.Exceptions;

namespace Core.Infrastructure.Storage;

/// <summary>
/// Reports whether Development blob storage has latched onto the local filesystem fallback.
/// </summary>
public interface IBlobStorageFallbackStatus
{
    bool IsUsingLocalFallback { get; }
    string ConfiguredProvider { get; }
    string? FallbackReason { get; }
}

/// <summary>
/// DI configuration for blob storage.
/// Reads BlobStorage.Provider from config and registers the appropriate implementation.
/// In Development, wraps cloud providers with ResilientDevelopmentBlobStorage so missing/unreachable
/// cloud credentials gracefully latch to LocalBlobStorage instead of throwing 500s.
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

        services.TryAddSingleton<LocalBlobStorage>();
        services.TryAddSingleton<AzureBlobStorage>();
        services.TryAddSingleton<AwsS3BlobStorage>();
        services.TryAddSingleton<MinIOBlobStorage>();

        services.AddSingleton<IBlobStorage>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<BlobStorageSettings>>().Value;
            var provider = settings.Provider ?? "Local";
            var env = sp.GetService<IHostEnvironment>();

            IBlobStorage? cloudStorage = provider.ToLowerInvariant() switch
            {
                "azureblob" or "azure" => sp.GetRequiredService<AzureBlobStorage>(),
                "awss3" or "aws" or "s3" or "cloudflare" or "r2" =>
                    sp.GetRequiredService<AwsS3BlobStorage>(),
                "minio" => sp.GetRequiredService<MinIOBlobStorage>(),
                _ => null,
            };

            if (cloudStorage is null)
                return sp.GetRequiredService<LocalBlobStorage>();

            if (env?.IsDevelopment() == true)
            {
                return new ResilientDevelopmentBlobStorage(
                    cloudStorage,
                    sp.GetRequiredService<LocalBlobStorage>(),
                    provider,
                    sp.GetRequiredService<ILogger<ResilientDevelopmentBlobStorage>>()
                );
            }

            return cloudStorage;
        });

        return services;
    }
}

/// <summary>
/// Development-only resilient wrapper that transparently latches onto <see cref="LocalBlobStorage"/>
/// when the configured cloud provider fails due to missing dev credentials, DNS/network issues,
/// or endpoint configuration errors.
/// </summary>
internal sealed class ResilientDevelopmentBlobStorage
    : IBlobStorage,
        IBlobStorageFallbackStatus,
        IDisposable
{
    private readonly IBlobStorage _primary;
    private readonly LocalBlobStorage _fallback;
    private readonly ILogger<ResilientDevelopmentBlobStorage> _logger;
    private volatile bool _latchedFallback;
    private int _warningLogged;

    public ResilientDevelopmentBlobStorage(
        IBlobStorage primary,
        LocalBlobStorage fallback,
        string configuredProvider,
        ILogger<ResilientDevelopmentBlobStorage> logger
    )
    {
        _primary = primary;
        _fallback = fallback;
        ConfiguredProvider = configuredProvider;
        _logger = logger;
    }

    public bool IsUsingLocalFallback => _latchedFallback;
    public string ConfiguredProvider { get; }
    public string? FallbackReason { get; private set; }

    public async Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.UploadAsync(container, fileName, data, contentType, ct);

        MemoryStream? buffered = null;
        try
        {
            var startPosition = 0L;
            var uploadStream = data;
            if (data.CanSeek)
            {
                startPosition = data.Position;
            }
            else
            {
                buffered = new MemoryStream();
                await data.CopyToAsync(buffered, ct);
                buffered.Position = 0;
                uploadStream = buffered;
            }

            try
            {
                return await _primary.UploadAsync(
                    container,
                    fileName,
                    uploadStream,
                    contentType,
                    ct
                );
            }
            catch (Exception ex) when (ShouldFallback(ex, ct))
            {
                LatchFallback(ex);
                if (buffered is not null)
                {
                    buffered.Position = 0;
                    return await _fallback.UploadAsync(
                        container,
                        fileName,
                        buffered,
                        contentType,
                        ct
                    );
                }

                if (data.CanSeek)
                    data.Position = startPosition;

                return await _fallback.UploadAsync(container, fileName, data, contentType, ct);
            }
        }
        finally
        {
            if (buffered is not null)
                await buffered.DisposeAsync();
        }
    }

    public async Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.DownloadAsync(container, fileName, ct);

        try
        {
            return await _primary.DownloadAsync(container, fileName, ct);
        }
        catch (Exception ex) when (ShouldFallback(ex, ct))
        {
            LatchFallback(ex);
            return await _fallback.DownloadAsync(container, fileName, ct);
        }
    }

    public async Task<bool> DeleteAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.DeleteAsync(container, fileName, ct);

        try
        {
            return await _primary.DeleteAsync(container, fileName, ct);
        }
        catch (Exception ex) when (ShouldFallback(ex, ct))
        {
            LatchFallback(ex);
            return await _fallback.DeleteAsync(container, fileName, ct);
        }
    }

    public async Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.GetUrlAsync(container, fileName, expiry, ct);

        try
        {
            return await _primary.GetUrlAsync(container, fileName, expiry, ct);
        }
        catch (Exception ex) when (ShouldFallback(ex, ct))
        {
            LatchFallback(ex);
            return await _fallback.GetUrlAsync(container, fileName, expiry, ct);
        }
    }

    public async Task<bool> ExistsAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.ExistsAsync(container, fileName, ct);

        try
        {
            return await _primary.ExistsAsync(container, fileName, ct);
        }
        catch (Exception ex) when (ShouldFallback(ex, ct))
        {
            LatchFallback(ex);
            return await _fallback.ExistsAsync(container, fileName, ct);
        }
    }

    public async Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
        string container,
        string? prefix = null,
        CancellationToken ct = default
    )
    {
        if (_latchedFallback)
            return await _fallback.ListAsync(container, prefix, ct);

        try
        {
            return await _primary.ListAsync(container, prefix, ct);
        }
        catch (Exception ex) when (ShouldFallback(ex, ct))
        {
            LatchFallback(ex);
            return await _fallback.ListAsync(container, prefix, ct);
        }
    }

    private static bool ShouldFallback(Exception ex, CancellationToken callerCt)
    {
        if (callerCt.IsCancellationRequested)
            return false;

        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (
                current
                is HttpRequestException
                    or SocketException
                    or TimeoutException
                    or UriFormatException
                    or AuthenticationException
                    or AmazonServiceException
                    or AmazonClientException
                    or RequestFailedException
                    or MinioException
                    or InvalidOperationException
            )
            {
                return true;
            }
        }

        return false;
    }

    private void LatchFallback(Exception ex)
    {
        FallbackReason ??= $"{ex.GetType().Name}: {ex.Message}";
        _latchedFallback = true;

        if (Interlocked.Exchange(ref _warningLogged, 1) == 0)
        {
            _logger.LogWarning(
                ex,
                "[DEV BLOB FALLBACK] Cloud blob provider '{Provider}' failed in Development ({Message}). Latching blob storage operations to LocalBlobStorage.",
                ConfiguredProvider,
                ex.Message
            );
        }
    }

    public void Dispose()
    {
        if (_primary is IDisposable disposable)
            disposable.Dispose();
    }
}
