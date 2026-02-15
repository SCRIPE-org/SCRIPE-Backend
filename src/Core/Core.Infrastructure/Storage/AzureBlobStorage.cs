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
    private readonly BlobServiceClient _client;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<AzureBlobStorage> _logger;

    public AzureBlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<AzureBlobStorage> logger
    )
    {
        _settings = settings.Value;
        _client = new BlobServiceClient(_settings.ConnectionString);
        _logger = logger;
    }

    public async Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, ct);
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
        var containerClient = await GetContainerAsync(container, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        if (!await blobClient.ExistsAsync(ct))
            return null;

        var response = await blobClient.DownloadStreamingAsync(cancellationToken: ct);
        return response.Value.Content;
    }

    public async Task<bool> DeleteAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, ct);
        var blobClient = containerClient.GetBlobClient(fileName);

        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);
        if (response.Value)
            _logger.LogDebug("Deleted Azure blob: {Container}/{FileName}", container, fileName);

        return response.Value;
    }

    public async Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        var containerClient = await GetContainerAsync(container, ct);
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
        var containerClient = await GetContainerAsync(container, ct);
        var blobClient = containerClient.GetBlobClient(fileName);
        return await blobClient.ExistsAsync(ct);
    }

    private async Task<BlobContainerClient> GetContainerAsync(
        string container,
        CancellationToken ct
    )
    {
        var resolved = ResolveContainer(container);
        var containerClient = _client.GetBlobContainerClient(resolved);
        await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
        return containerClient;
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}
