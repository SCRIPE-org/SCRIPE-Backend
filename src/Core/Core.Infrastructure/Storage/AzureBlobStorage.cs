using System.Collections.Concurrent;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Storage;

/// <summary>
/// Azure Blob Storage provider.
/// Uses Azure.Storage.Blobs SDK. Containers are auto-created on first upload.
/// </summary>
public sealed class AzureBlobStorage : IBlobStorage
{
    private readonly Lazy<BlobServiceClient> _client;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<AzureBlobStorage> _logger;
    private readonly ConcurrentDictionary<string, bool> _ensuredContainers = new(
        StringComparer.OrdinalIgnoreCase
    );

    public AzureBlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<AzureBlobStorage> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
        _client = new Lazy<BlobServiceClient>(CreateClient);
    }

    private BlobServiceClient CreateClient()
    {
        if (string.IsNullOrWhiteSpace(_settings.ConnectionString))
            throw new InvalidOperationException(
                "Azure Blob Storage ConnectionString is not configured."
            );

        return new BlobServiceClient(_settings.ConnectionString);
    }

    public async Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: true, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        var headers = new BlobHttpHeaders
        {
            ContentType = contentType ?? "application/octet-stream",
        };

        await blobClient.UploadAsync(data, new BlobUploadOptions { HttpHeaders = headers }, ct);
        _logger.LogDebug("Uploaded blob to Azure: {Container}/{FileName}", container, fileName);

        return blobClient.Uri.ToString();
    }

    public async Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: false, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        try
        {
            var response = await blobClient.DownloadStreamingAsync(cancellationToken: ct);
            return response.Value.Content;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task<bool> DeleteAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: false, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        try
        {
            var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);
            if (response.Value)
                _logger.LogDebug("Deleted Azure blob: {Container}/{FileName}", container, fileName);

            return response.Value;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return false;
        }
    }

    public async Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: false, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        if (expiry.HasValue && blobClient.CanGenerateSasUri)
        {
            var sasBuilder = new BlobSasBuilder(
                BlobContainerSasPermissions.Read,
                DateTimeOffset.UtcNow.Add(expiry.Value)
            )
            {
                BlobContainerName = ResolveContainer(container),
                BlobName = fileName,
            };
            return blobClient.GenerateSasUri(sasBuilder).ToString();
        }

        return blobClient.Uri.ToString();
    }

    public async Task<bool> ExistsAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: false, ct);
        var blobClient = containerClient.GetBlobClient(fileName);
        try
        {
            return await blobClient.ExistsAsync(ct);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
        string container,
        string? prefix = null,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, createIfMissing: false, ct);
        try
        {
            if (!await containerClient.ExistsAsync(ct))
                return [];

            var results = new List<BlobObjectSummary>();
            await foreach (
                var item in containerClient.GetBlobsAsync(
                    traits: BlobTraits.None,
                    states: BlobStates.None,
                    prefix: prefix,
                    cancellationToken: ct
                )
            )
            {
                results.Add(new BlobObjectSummary(item.Name, item.Properties.LastModified));
            }
            return results;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return [];
        }
    }

    private async Task<BlobContainerClient> GetContainerAsync(
        string container,
        bool createIfMissing,
        CancellationToken ct
    )
    {
        var resolved = ResolveContainer(container);
        var containerClient = _client.Value.GetBlobContainerClient(resolved);
        if (createIfMissing && !_ensuredContainers.ContainsKey(resolved))
        {
            await containerClient.CreateIfNotExistsAsync(
                PublicAccessType.None,
                cancellationToken: ct
            );
            _ensuredContainers.TryAdd(resolved, true);
        }
        return containerClient;
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}
