# File Management

> Chunked uploads, resumable downloads, download sessions, ETag caching, and centralized file operations via `IFileService`.

---

## Overview

The file management system handles large file uploads via chunking, supports resumable downloads with HTTP Range headers, provides secure download sessions with expiring URLs, and implements ETag caching for efficient file delivery. All file operations (save, load, sanitize, MIME detection) are centralized in `IFileService` — consumed by controllers, background workers, and email processing.

---

## IFileService — Centralized File Abstraction

> **Location**: `Core.Application/Abstractions/IFileService.cs` → `Core.Infrastructure/Services/FileService.cs`

All components that need file operations depend on `IFileService` — no direct `System.IO` anywhere outside Infrastructure.

### Interface

```csharp
public interface IFileService
{
    Task<string> SaveFileAsync(Stream stream, string fileName, string scheme);
    Task<FileContent?> LoadFileAsync(string url);
    string GetContentType(string fileExtension);
    string SanitizeFileName(string fileName);
    string GenerateUniqueFileName(string originalFileName);
}

public sealed record FileContent(string FileName, byte[] Content, string ContentType);
```

### Method Details

| Method | Purpose | Consumers |
|--------|---------|-----------|
| `SaveFileAsync` | Save stream to disk under scheme directory, return URL path | `ImageUploadController`, `UploadsController` |
| `LoadFileAsync` | Load file from URL path → `FileContent` with binary, name, MIME | `EmailSendingWorker`, `EmailJobProcessor` |
| `GetContentType` | Map file extension → MIME type (15 types supported) | `EmailSendingWorker`, `EmailJobProcessor` |
| `SanitizeFileName` | Unicode-safe filename sanitization (remove unsafe chars) | `ImageUploadController` |
| `GenerateUniqueFileName` | Generate `{8hex}_{sanitized}.ext` for collision-free naming | `ImageUploadController` |

### Storage Schemes

| Scheme | Physical Path | URL Path | Purpose |
|--------|--------------|----------|---------|
| `email-images` | `FileHost/email-images/` | `/files/email-images/` | Inline images in email body |
| `email-attachments` | `FileHost/email-attachments/` | `/files/email-attachments/` | Email file attachments |
| `avatars` | `FileHost/avatars/` | `/files/avatars/` | Profile avatars |
| `logos` | `FileHost/logos/` | `/files/logos/` | Tenant logos |

### MIME Type Mapping

```csharp
// FileService.GetContentType — 15 types supported
".pdf"  → "application/pdf"
".jpg"  → "image/jpeg"
".jpeg" → "image/jpeg"
".png"  → "image/png"
".gif"  → "image/gif"
".webp" → "image/webp"
".doc"  → "application/msword"
".docx" → "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
".xls"  → "application/vnd.ms-excel"
".xlsx" → "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
".csv"  → "text/csv"
".txt"  → "text/plain"
".zip"  → "application/zip"
".rar"  → "application/x-rar-compressed"
".svg"  → "image/svg+xml"
// Default: "application/octet-stream"
```

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/uploads` | ✅ | Upload file (supports chunked) |
| `POST` | `/api/v1/images/upload-image` | ✅ | Upload email image (via `IFileService`) |
| `POST` | `/api/v1/images/upload-attachment` | ✅ | Upload email attachment (via `IFileService`) |
| `GET` | `/api/downloads/{path}` | ✅ | Download file (direct, resumable) |
| `POST` | `/api/downloads/session` | ✅ | Create secure download session |
| `GET` | `/api/downloads/session/{id}` | ❌ | Download via session (anonymous, expiring) |

---

## Backend Implementation

### Upload (Chunked)

For large files, the upload is split into chunks:

1. Client sends file metadata (name, size, total chunks)
2. Each chunk is uploaded via `POST /api/uploads` with:
   - `ChunkIndex`: 0-based chunk number
   - `TotalChunks`: total count
   - `UploadId`: identifier linking chunks
   - `File`: chunk data (multipart form)
3. Server writes each chunk to temp storage
4. When last chunk received: assemble final file
5. Return file path

### Email Image/Attachment Upload

Both `/api/v1/images` endpoints delegate entirely to `IFileService`:

```csharp
// ImageUploadController — zero business logic
var uniqueName = _fileService.GenerateUniqueFileName(file.FileName);
var sanitized = _fileService.SanitizeFileName(uniqueName);
using var stream = file.OpenReadStream();
var url = await _fileService.SaveFileAsync(stream, sanitized, "email-images");
return Ok(new { url });
```

### Upload Security

| Check | Description |
|-------|-------------|
| **Extension whitelist** | Only allowed extensions (jpg, png, pdf, xlsx, etc.) |
| **Max file size** | 5 MB for images, 10 MB for attachments |
| **Content-type validation** | Verify MIME type matches extension |
| **Filename sanitization** | `IFileService.SanitizeFileName()` — Unicode-safe |
| **Collision prevention** | `IFileService.GenerateUniqueFileName()` — 8-hex prefix |

### Download (Resumable)

Supports HTTP Range headers for resumable downloads:

1. Client requests `GET /api/downloads/{path}`
2. Server checks authentication + authorization
3. If `Range` header present: serve partial content (206 Partial Content)
4. If no `Range` header: serve full file (200 OK)
5. Response includes:
   - `Accept-Ranges: bytes`
   - `Content-Range: bytes 0-999/5000` (for partial)
   - `ETag: "{hash}"` (for caching)

### Download Sessions

For sharing files with external users (e.g., export links):

1. An authenticated caller creates a session with `POST /api/v1/downloads/session`
2. Server generates a unique session ID with:
   - File path
   - Expiration time (configurable, default 24 hours)
   - Max download count (optional)
3. Returns session URL: `/api/downloads/session/{id}`
4. Anyone with the URL can download until expired/exhausted

### ETag Caching

- Server generates `ETag` from file hash
- If client sends `If-None-Match` with matching ETag: return 304 Not Modified
- Saves bandwidth for unchanged files

### Static File Serving

The `StaticFileMiddleware` serves uploaded files directly:

```csharp
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadPath),
    RequestPath = "/uploads"
});
```

---

## Frontend Integration

### Upload Usage

```typescript
// Avatar upload
const formData = new FormData();
formData.append('image', selectedFile);
await api.post('/api/v1/account/dossier/avatar', formData, {
    headers: { 'Content-Type': 'multipart/form-data' }
});

// Email image upload (via IFileService)
const formData = new FormData();
formData.append('file', imageFile);
const { url } = await api.post('/api/v1/images/upload-image', formData);
// url = "/files/email-images/abc12345_image.png"

// Email attachment upload (via IFileService)
const { url } = await api.post('/api/v1/images/upload-attachment', formData);
// url = "/files/email-attachments/def67890_report.pdf"
```

### Download Usage

```typescript
// Direct download
window.open(`${API_BASE}/api/downloads/${filePath}`, '_blank');

// Session download (for sharing)
const { sessionUrl } = await api.post('/api/downloads/session', { filePath });
copyToClipboard(sessionUrl);
```

---

## Related Features

- [Profile Management](profile-management.md) — Avatar upload/remove
- [Tenant Management](tenant-management.md) — Logo upload
- [Messaging & Communication](../messaging-communication-center.md) — Email images & attachments
- [Dashboard & Analytics](dashboard-analytics.md) — Export downloads
- [Audit Logging](audit-logging.md) — Export downloads
