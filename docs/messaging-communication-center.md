# 10.2 Messaging & Communication Center

> Database-stored bilingual templates, manual email composer, and notification sender — all admin-facing.

---

## Architecture

```mermaid
graph TB
    subgraph "Admin Panel Pages"
        P1[Email Composer]
        P2[Message Templates]
        P3[Notification Sender]
    end

    subgraph "API Controllers (Thin Connectors)"
        EC[EmailsController<br/>Pure AstraFlow]
        MTC[MessageTemplatesController<br/>AstraFlow + ITemplateRenderer]
        IUC[ImageUploadController<br/>IFileService]
        NC[NotificationsController<br/>Pure AstraFlow]
    end

    subgraph "Application Layer (SCRIPE)"
        CMD[Commands<br/>SendManualEmail, SendBulk, etc.]
        QRY[Queries<br/>GetSentEmails, Statistics, etc.]
    end

    subgraph "Core Services"
        TR[ITemplateRenderer<br/>Scriban engine]
        FS[IFileService<br/>File operations]
        ES[IEmailSender<br/>SMTP delivery]
    end

    subgraph "Background Workers"
        ESW[EmailSendingWorker<br/>Polls pending emails]
        EJP[EmailJobProcessor<br/>Hangfire jobs]
    end

    subgraph "Database"
        MT[(MessageTemplate)]
        SEL[(SentEmailLog)]
    end

    P1 --> EC
    P1 --> IUC
    P2 --> MTC
    P3 --> NC
    EC --> CMD
    EC --> QRY
    MTC --> CMD
    MTC --> QRY
    CMD --> TR
    CMD --> ES
    ESW --> ES
    EJP --> ES
    ESW -->|IFileService| FS
    EJP -->|IFileService| FS
    IUC -->|IFileService| FS
    CMD --> SEL
    MTC --> MT
```

---

## Clean Architecture Compliance

All controllers are **thin connectors** — zero business logic:

| Controller | Dependencies | Pattern |
|---|---|---|
| `EmailsController` | `IMediator` | Pure AstraFlow delegation |
| `MessageTemplatesController` | `IMediator`, `ITemplateRenderer` | AstraFlow + service for preview |
| `ImageUploadController` | `IFileService` | Service abstraction for uploads |
| `NotificationsController` | `IMediator`, `ICurrentUser`, `IIdEncryption` | Pure AstraFlow delegation |

> **Key refactoring**: `ImageUploadController` no longer contains inline file I/O, path construction, or filename sanitization. All file operations delegate to `IFileService`. `MessageTemplatesController` no longer contains duplicated Scriban rendering — uses `ITemplateRenderer.RenderRaw()`.

---

## Message Templates

### Concept

Templates are database-stored email/SMS bodies with `{{placeholder}}` support (Scriban engine). They support:

- **Bilingual**: Same `Key` with different `Language` ("en" / "ar")
- **Tenant overrides**: Tenants can customize system templates (fallback to system-wide if no override)
- **Multiple channels**: Email, SMS, Push
- **Live preview**: Renders template with sample data via `ITemplateRenderer.RenderRaw()`

### Template Structure

| Field | Description |
|-------|-------------|
| `Key` | Logical identifier: `"welcome-email"`, `"password-reset"` |
| `Channel` | `Email`, `SMS`, or `Push` |
| `Subject` | Email subject line (null for SMS) — supports `{{placeholders}}` |
| `Body` | HTML or text content with `{{placeholders}}` |
| `Language` | `"en"` or `"ar"` |
| `TenantId` | `null` = system-wide, `Guid` = tenant-specific override |
| `PlaceholderSchema` | JSON schema defining placeholder types and sample values |
| `DesignVariables` | JSON for colors, fonts, logo URL, footer |

**Unique constraint**: `(Key, Language, TenantId)` — ensures one template per key/language/tenant combination.

### Template Rendering Architecture

```csharp
// ITemplateRenderer — centralized in Core.Application/Abstractions
public interface ITemplateRenderer
{
    // Render by template key (database lookup)
    Task<RenderedTemplate> RenderAsync(
        string templateKey, string language, Guid? tenantId,
        Dictionary<string, string> placeholders, CancellationToken ct);

    // Render raw template strings directly (for preview endpoint)
    RenderedTemplate RenderRaw(
        string? subjectTemplate, string bodyTemplate,
        Dictionary<string, string>? placeholders);
}
```

- **`RenderAsync`**: Looks up template by key + language + tenantId, renders with Scriban
- **`RenderRaw`**: Renders inline template strings for the preview endpoint
- Both use the same Scriban engine internally — no code duplication

### Default Templates (10 × 2 Languages = 20 Records)

All templates are professional, responsive HTML with Outlook-safe table layout, gradient headers, CTA buttons, RTL Arabic support, and inlined CSS.

| Key | Channel | Description | Key Placeholders |
|-----|---------|-------------|------------------|
| `welcome-email` | Email | New admin welcome | `Name`, `Username`, `CompanyName`, `LoginUrl` |
| `password-reset` | Email | Password reset link | `Name`, `ResetUrl`, `ExpiryHours` |
| `email-verification` | Email | Email address verification | `Name`, `VerificationUrl` |
| `invoice-notification` | Email | Invoice/payment receipt | `Name`, `InvoiceNumber`, `Amount`, `DueDate` |
| `account-update` | Email | Account settings changed | `Name`, `ChangeDescription`, `ChangedAt` |
| `system-notification` | Email | General system alerts | `Name`, `Title`, `Message`, `ActionUrl` |
| `invitation-email` | Email | User invitation | `Name`, `InviterName`, `CompanyName`, `InviteUrl` |
| `subscription-renewal` | Email | Subscription expiry notice | `Name`, `PlanName`, `RenewalDate`, `Amount` |
| `two-factor-code` | Email | 2FA verification code | `Name`, `OtpCode`, `ExpiryMinutes` |
| `monthly-report` | Email | Monthly activity summary | `Name`, `MonthName`, `Year`, `TotalUsers` |

> Templates are seeded via `MessageTemplateSeeder.SeedIfEmptyAsync()` — only if the table is empty.

---

## Email Processing Architecture

### Flow: Send → Queue → Deliver

```mermaid
flowchart LR
    A[SendManualEmailCommand] -->|render template| B[ITemplateRenderer]
    B --> C[SentEmailLog<br/>Status: Pending]
    C --> D{Delivery Method}
    D -->|Background Worker| E[EmailSendingWorker]
    D -->|Hangfire Job| F[EmailJobProcessor]
    E -->|IFileService| G[Load Attachments]
    F -->|IFileService| G
    G --> H[IEmailSender<br/>SMTP]
    H -->|Success| I[Status: Sent]
    H -->|Failure| J[Retry with Backoff]
    J -->|Max retries| K[Status: Failed]
```

### Attachment Handling (Centralized)

Both `EmailSendingWorker` and `EmailJobProcessor` use `IFileService.LoadFileAsync()` to load attachments:

```csharp
// Shared pattern in both workers — zero duplicated code
private async Task<List<EmailAttachment>> LoadAttachmentsAsync(string attachmentsCsv)
{
    var result = new List<EmailAttachment>();
    var urls = attachmentsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries);
    foreach (var url in urls)
    {
        var file = await _fileService.LoadFileAsync(url);
        if (file != null)
            result.Add(new EmailAttachment(file.FileName, file.Content, file.ContentType));
    }
    return result;
}
```

`IFileService.LoadFileAsync` handles: URL parsing → path resolution → file reading → MIME type detection.

### Retry Strategy (EmailSendingWorker)

- **Max auto-retries**: 3
- **Backoff**: Exponential (30s → 2min → 8min)
- **Final status**: `Failed` after all retries exhausted

---

## File Operations (IFileService)

All file operations are centralized in `IFileService` (Application layer abstraction) and `FileService` (Infrastructure implementation):

| Method | Purpose |
|--------|---------|
| `SaveFileAsync(stream, fileName, scheme)` | Save file to disk under scheme directory |
| `LoadFileAsync(url)` | Load file from URL → returns `FileContent(FileName, Content, ContentType)` |
| `GetContentType(extension)` | Resolve MIME type (15 types mapped) |
| `SanitizeFileName(name)` | Unicode-safe sanitization of filenames |
| `GenerateUniqueFileName(name)` | Generate `{8hex}_{sanitized}.ext` pattern |

### Storage Schemes

| Scheme | Directory | Purpose |
|--------|-----------|---------|
| `email-images` | `FileHost/email-images/` | Inline images in email body |
| `email-attachments` | `FileHost/email-attachments/` | Email file attachments |
| `avatars` | `FileHost/avatars/` | Profile avatars |
| `logos` | `FileHost/logos/` | Tenant logos |

---

## API Endpoints

### Image Upload — `/api/v1/images`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `POST` | `/upload-image` | `emails.create` | Upload image for email body (max 5 MB, jpg/png/gif/webp) |
| `POST` | `/upload-attachment` | `emails.create` | Upload email attachment (max 10 MB, any type) |

Both delegate to `IFileService.SaveFileAsync()` with `GenerateUniqueFileName()` for collision-free naming.

### Message Templates — `/api/v1/message-templates`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/` | `message-templates.view` | Paginated list (filter by channel, category, language, isActive) |
| `GET` | `/{id}` | `message-templates.view` | Get by ID |
| `POST` | `/` | `message-templates.create` | Create template |
| `PUT` | `/{id}` | `message-templates.update` | Update template (auto-increments version) |
| `DELETE` | `/{id}` | `message-templates.delete` | Soft delete |
| `POST` | `/preview` | `message-templates.view` | Render template with sample data via `ITemplateRenderer.RenderRaw()` |

### Email Composer — `/api/v1/emails`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `POST` | `/send` | `emails.create` | Send email (freeform or template-based) |
| `POST` | `/send-bulk` | `emails.create` | Send bulk emails to multiple recipients |
| `GET` | `/search-recipients?search=` | `emails.view` | Autocomplete: search admins/users |
| `GET` | `/sent` | `emails.view` | Paginated sent email history |
| `GET` | `/{id}` | `emails.view` | Get single sent email detail |
| `GET` | `/statistics` | `emails.view` | Email statistics (totals by status, time-based counts) |
| `POST` | `/{id}/resend` | `emails.create` | Resend a previously sent or failed email |
| `DELETE` | `/{id}` | `emails.create` | Cancel a pending email |

#### Send Email Request

```jsonc
{
    "recipientEmail": "admin@example.com",
    "recipientId": "encrypted-guid",
    "recipientType": "Admin",
    "subject": "Important Update",
    "body": "<p>Hello...</p>",
    // OR use a template:
    "templateKey": "welcome-email",
    "templateLanguage": "en",           // Overrides user's language preference
    "templatePlaceholders": { "Name": "Ahmed", "Username": "ahmed.ali" },
    // Optional enhancements:
    "scheduledAt": "2026-02-20T14:00:00Z",
    "attachments": ["/files/email-attachments/abc123_report.pdf"],
    "cc": "manager@example.com",
    "bcc": "archive@example.com",
    "signatureHtml": "<p>— Ahmed Ali, CTO</p>"
}
```

### Notification Sender — `/api/v1/notifications`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/` | `notifications.view` | Paginated notifications for current user |
| `GET` | `/unread-count` | `notifications.view` | Unread count (bell badge) |
| `GET` | `/preferences` | `notifications.view` | Notification preferences |
| `GET` | `/search-targets?search=` | `notifications.create` | Search admins + roles |
| `POST` | `/send` | `notifications.create` | Send in-app notification |
| `PATCH` | `/{id}/read` | `notifications.update` | Mark as read |
| `PATCH` | `/read-all` | `notifications.update` | Mark all as read |
| `DELETE` | `/{id}` | `notifications.delete` | Delete notification |
| `PUT` | `/preferences` | `notifications.update` | Update preferences |

---

## Permissions

| Resource | Actions | Category |
|----------|---------|----------|
| `message-templates` | `view`, `create`, `update`, `delete` | Messaging |
| `emails` | `view`, `create` | Messaging |
| `notifications` | `view`, `create`, `update`, `delete` | Notification Management |

All auto-assigned to `SYSTEM_SUPER_ADMIN`.

---

## Menu Items

| Label | Route | Icon | Guard |
|-------|-------|------|-------|
| Email Composer | `/messaging/email-composer` | Mail | `emails.view` |
| Message Templates | `/messaging/templates` | FileText | `message-templates.view` |
| Notification Sender | `/messaging/notifications` | Bell | `notifications.view` |

All placed under the **System** menu group.
