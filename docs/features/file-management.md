# File Management

> Chunked uploads, resumable downloads, download sessions, and ETag caching.

---

## Overview

The file management system handles large file uploads via chunking, supports resumable downloads with HTTP Range headers, provides secure download sessions with expiring URLs, and implements ETag caching for efficient file delivery. Used for avatar uploads, tenant logos, document attachments, and report exports.

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/uploads` | ✅ | Upload file (supports chunked) |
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

### Upload Security

| Check | Description |
|-------|-------------|
| **Extension whitelist** | Only allowed extensions (jpg, png, pdf, xlsx, etc.) |
| **Max file size** | Configurable per upload type |
| **Content-type validation** | Verify MIME type matches extension |
| **Filename sanitization** | Remove special characters, generate safe filename |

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

1. Authenticated admin creates a session: `POST /api/downloads/session`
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

Avatar and logo URLs are served as `/uploads/avatars/{filename}` and `/uploads/logos/{filename}`.

---

## Frontend Integration

### Upload Usage

```typescript
// Avatar upload
const formData = new FormData();
formData.append('file', selectedFile);
await api.post('/api/auth/admin/me/avatar', formData, {
    headers: { 'Content-Type': 'multipart/form-data' }
});

// Tenant logo upload
await api.post(`/api/tenants/${tenantId}/logo`, formData);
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
- [Dashboard & Analytics](dashboard-analytics.md) — Export downloads
- [Audit Logging](audit-logging.md) — Export downloads
