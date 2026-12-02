# 10.1 Cloud Storage Abstraction

> Switch between Local, Azure Blob, AWS S3, and MinIO with a single config change.

---

## Architecture
  
```mermaid
graph LR
    APP[Application Layer] -->|depends on| IBS[IBlobStorage]
    IBS -->|"Local"| LOCAL[LocalBlobStorage]
    IBS -->|"Azure"| AZURE[AzureBlobStorage]
    IBS -->|"AWS"| AWS[AwsS3BlobStorage]
    IBS -->|"MinIO"| MINIO[MinIOBlobStorage]
    CONFIG[appsettings.json] -->|Provider| DI[BlobStorageConfiguration]
    DI -->|registers| IBS
```

---

## IBlobStorage Interface

All providers implement these 5 operations:

| Method | Signature | Returns |
|--------|-----------|---------|
| **Upload** | `UploadAsync(container, fileName, stream, contentType?)` | URL to the uploaded file |
| **Download** | `DownloadAsync(container, fileName)` | `Stream?` (null if not found) |
| **Delete** | `DeleteAsync(container, fileName)` | `true` if deleted, `false` if not found |
| **Get URL** | `GetUrlAsync(container, fileName, expiry?)` | Signed/SAS URL (cloud) or relative URL (local) |
| **Exists** | `ExistsAsync(container, fileName)` | `true` if file exists |

> **Container** = logical grouping (e.g. `"avatars"`, `"tenant-logos"`, `"documents"`).
> If `ContainerPrefix` is set, it's prepended automatically (e.g. `"dev-avatars"`).

---

## Providers

### Local (Default — Development)
- Files stored at `{ContentRoot}/{BasePath}/{container}/{fileName}`
- URLs served via `{RequestPath}/{container}/{fileName}`
- Auto-creates directories on upload

### Azure Blob Storage
- Uses `Azure.Storage.Blobs` SDK
- Auto-creates containers with `PublicAccessType.None`
- SAS URL generation with configurable expiry
- Requires `ConnectionString` in settings

### AWS S3
- Uses `AWSSDK.S3`
- Auto-creates buckets on first upload
- Pre-signed URLs with configurable expiry
- Supports explicit credentials (`AwsAccessKey`/`AwsSecretKey`) or IAM role chain

### MinIO (Self-Hosted S3-Compatible)
- Uses `Minio` SDK
- Auto-creates buckets on first upload
- Presigned URLs with configurable expiry (default 1 hour)
- Configurable SSL via `MinIOUseSsl`

---

## Configuration

```json
"BlobStorage": {
    "Provider": "Local",
    "BasePath": "FileHost",
    "RequestPath": "/api/files/blobs",
    "ConnectionString": null,
    "ContainerPrefix": null,
    "AwsRegion": null,
    "AwsAccessKey": null,
    "AwsSecretKey": null,
    "MinIOAccessKey": null,
    "MinIOSecretKey": null,
    "MinIOUseSsl": false
}
```

| Setting | Used By | Description |
|---------|---------|-------------|
| `Provider` | All | `"Local"` / `"Azure"` / `"AwsS3"` / `"MinIO"` |
| `BasePath` | Local | Directory under content root (default: `FileHost`) |
| `RequestPath` | Local | URL prefix for serving files |
| `ConnectionString` | Azure, MinIO | Azure conn string or MinIO `host:port` |
| `ContainerPrefix` | All | Environment isolation: `"dev-"`, `"staging-"`, `"prod-"` |
| `AwsRegion` | AWS | e.g. `"us-east-1"` |
| `AwsAccessKey/Secret` | AWS | Explicit creds (prefer IAM roles in production) |
| `MinIOAccessKey/Secret` | MinIO | MinIO credentials |
| `MinIOUseSsl` | MinIO | HTTPS toggle |

---

## Usage

### Inject & Use

```csharp
public class AvatarService
{
    private readonly IBlobStorage _storage;
    public AvatarService(IBlobStorage storage) => _storage = storage;

    public async Task<string> UploadAvatar(Guid userId, Stream file)
    {
        var fileName = $"{userId}_{DateTime.UtcNow:yyyyMMddHHmmss}.png";
        return await _storage.UploadAsync("avatars", fileName, file, "image/png");
        // Local → "/api/files/blobs/avatars/abc123_20260216.png"
        // Azure → "https://account.blob.core.windows.net/avatars/abc123_20260216.png"
    }

    public async Task<string> GetSignedUrl(string fileName)
    {
        return await _storage.GetUrlAsync("avatars", fileName, TimeSpan.FromMinutes(15));
        // Returns a pre-signed/SAS URL that expires in 15 min
    }
}
```

### Switching Providers

Just change `appsettings.json` — no code changes needed:

```jsonc
// Development
"BlobStorage": { "Provider": "Local" }

// Staging (MinIO on-prem)
"BlobStorage": {
    "Provider": "MinIO",
    "ConnectionString": "minio.internal:9000",
    "MinIOAccessKey": "minioadmin",
    "MinIOSecretKey": "minioadmin"
}

// Production (Azure)
"BlobStorage": {
    "Provider": "Azure",
    "ConnectionString": "DefaultEndpointsProtocol=https;AccountName=...;AccountKey=...;",
    "ContainerPrefix": "prod-"
}
```

---

## DI Registration

```csharp
// Already wired in Program.cs:
builder.Services.AddBlobStorage(builder.Configuration);
```

The `AddBlobStorage` extension reads `BlobStorage:Provider` from config and registers the matching `IBlobStorage` implementation as a singleton.
