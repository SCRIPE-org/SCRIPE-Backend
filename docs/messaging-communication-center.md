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

    subgraph "API"
        EC[EmailsController]
        MTC[MessageTemplatesController]
        NC[NotificationsController]
    end

    subgraph "Core Services"
        TR[TemplateRenderer]
        EQ[EmailQueue]
    end

    subgraph "Database"
        MT[(MessageTemplate)]
        SEL[(SentEmailLog)]
    end

    P1 --> EC
    P2 --> MTC
    P3 --> NC
    EC -->|render| TR
    EC -->|queue| EQ
    MTC --> MT
    EC --> SEL
```

---

## Message Templates

### Concept

Templates are database-stored email/SMS bodies with `{{placeholder}}` support. They support:

- **Bilingual**: Same `Key` with different `Language` ("en" / "ar")
- **Tenant overrides**: Tenants can customize system templates (fallback to system-wide if no override)
- **Multiple channels**: Email, SMS, Push

### Template Structure

| Field | Description |
|-------|-------------|
| `Key` | Logical identifier: `"welcome-email"`, `"password-reset"` |
| `Channel` | `Email`, `SMS`, or `Push` |
| `Subject` | Email subject line (null for SMS) — supports `{{placeholders}}` |
| `Body` | HTML or text content with `{{placeholders}}` |
| `Language` | `"en"` or `"ar"` |
| `TenantId` | `null` = system-wide, `Guid` = tenant-specific override |
| `AvailablePlaceholders` | Comma-separated: `"Name,Username,CompanyName"` |

**Unique constraint**: `(Key, Language, TenantId)` — ensures one template per key/language/tenant combination.

### Placeholder Rendering

```csharp
// TemplateRenderer replaces {{Key}} with values (case-insensitive)
ITemplateRenderer.Render(
    "Welcome {{Name}}, your username is {{Username}}",
    new Dictionary<string, string> { ["Name"] = "Ahmed", ["Username"] = "ahmed.ali" }
);
// → "Welcome Ahmed, your username is ahmed.ali"
```

Unmatched placeholders are preserved as-is.

### Default Templates (10 × 2 Languages = 20 Records)

All templates are professional, responsive HTML with:
- Outlook-safe table layout
- Gradient headers with emoji icons
- CTA buttons (`.btn` class)
- Info cards (`.card` class)
- Shared CSS (inlined for email client compatibility)
- RTL support for Arabic versions
- `DesignVariables` JSON (colors, fonts, logo URL, footer)
- `PlaceholderSchema` JSON (key, type, required, sample value)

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

> Templates are seeded via `MessageTemplateSeeder.SeedIfEmptyAsync()` — only if the table is empty. Admins can freely customize or delete them afterward.

---

## API Endpoints

### Image Upload — `/api/v1/images`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `POST` | `/upload-image` | Authenticated | Upload image for email body (max 5 MB, jpg/png/gif/webp) |
| `POST` | `/upload-attachment` | Authenticated | Upload email attachment (max 10 MB, any type) |

Both return a `{ "url": "/api/files/blobs/..." }` response. Images are stored via `IBlobStorage`.

### Message Templates — `/api/v1/message-templates`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/` | `message-templates.view` | Paginated list (filter by channel, language) |
| `GET` | `/{id}` | `message-templates.view` | Get by ID |
| `POST` | `/` | `message-templates.create` | Create template |
| `PUT` | `/{id}` | `message-templates.update` | Update template |
| `DELETE` | `/{id}` | `message-templates.delete` | Soft delete |
| `POST` | `/preview` | `message-templates.view` | Preview: renders body with sample placeholders |

### Email Composer — `/api/v1/emails`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `POST` | `/send` | `emails.create` | Send email (freeform or template-based) |
| `GET` | `/recipients/search?q=` | `emails.view` | Autocomplete: search admins by username |
| `GET` | `/sent` | `emails.view` | Paginated sent email history |

#### Send Email Request

```jsonc
{
    "recipientEmail": "admin@example.com",
    "recipientId": "guid",              // Admin ID for tracking
    "recipientType": "Admin",
    "subject": "Important Update",
    "body": "<p>Hello...</p>",
    // OR use a template:
    "templateKey": "welcome-email",
    "templatePlaceholders": { "Name": "Ahmed", "Username": "ahmed.ali" },
    // Optional enhancements:
    "scheduledAt": "2026-02-20T14:00:00Z",  // Schedule future delivery (null = use configured delay)
    "attachments": ["/api/files/blobs/attachments/report.pdf"],  // Uploaded URLs
    "signatureHtml": "<p>— Ahmed Ali, CTO</p>"  // Appended to body before sending
}
```

When `templateKey` is provided, the system fetches the template, renders placeholders, and sends. The `SentEmailLog` records everything for audit.


### Notification Sender — `/api/v1/notifications`

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/search-targets?q=` | `notifications.create` | Autocomplete: search admins + roles |
| `POST` | `/send` | `notifications.create` | Send in-app notification |

Search targets returns both admins (by username) and roles (by name) with a `Type` field to distinguish them.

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
