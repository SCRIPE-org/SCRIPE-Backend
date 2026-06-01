# Notification Center

> **Location**: Core (cross-cutting infrastructure — not a standalone module)
>
> **Pattern**: Mirrors `AuditLog` architecture — any module can inject `INotificationService` to send notifications.

---

## Architecture Overview

```
┌──────────────┐    ┌──────────────────┐    ┌──────────────────┐
│  Any Module  │───▶│ INotificationSvc │───▶│ DB + SignalR Push │
│  (Inject)    │    │ (Core.App)       │    │ (Core.Infra)     │
└──────────────┘    └──────────────────┘    └──────────────────┘
                                                    │
                                            ┌───────┴────────┐
                                            │ NotificationHub│
                                            │ /hubs/notifs   │
                                            └───────┬────────┘
                                                    │ SignalR
                                            ┌───────┴────────┐
                                            │  Frontend Bell  │
                                            │  + Panel UI     │
                                            └────────────────┘
```

**Why Core, not Module?**
- Notifications are cross-cutting — every module might send them
- Data is user-scoped → stored in Identity database (`IdentityDbContext` implements `INotificationDbContext`)
- Same pattern as `IAuditService` — inject and call, no module dependency

---

## Domain Layer

### Entities

**`UserNotification`** — `Core.Domain/Entities/UserNotification.cs`

| Property | Type | Description |
|----------|------|-------------|
| `Id` | `Guid` | Primary key |
| `UserId` | `Guid` | Target user |
| `TenantId` | `Guid?` | Multi-tenant scoping |
| `Title` | `string` (200) | Short headline |
| `Body` | `string` (2000) | Full message body |
| `Type` | `NotificationType` | Info, Success, Warning, Error |
| `Category` | `NotificationCategory` | General, Security, System, Activity |
| `IsRead` | `bool` | Read status |
| `ReadAt` | `DateTime?` | When marked as read |
| `ActionUrl` | `string?` (500) | Deep-link URL |
| `MetadataJson` | `string?` | Additional JSON metadata |
| `CreatedAt` | `DateTime` | UTC timestamp |

**`NotificationPreference`** — `Core.Domain/Entities/NotificationPreference.cs`

| Property | Type | Description |
|----------|------|-------------|
| `Id` | `Guid` | Primary key |
| `UserId` | `Guid` | Owner |
| `Channel` | `NotificationChannel` | InApp, Email, SMS, Push |
| `Category` | `NotificationCategory` | General, Security, System, Activity |
| `Enabled` | `bool` | Whether enabled |
| `QuietHoursStart` | `TimeSpan?` | e.g., 22:00 |
| `QuietHoursEnd` | `TimeSpan?` | e.g., 08:00 |

### Enums (`Core.Domain/Enums/NotificationEnums.cs`)

| Enum | Values |
|------|--------|
| `NotificationType` | Info, Success, Warning, Error |
| `NotificationCategory` | General, Security, System, Activity |
| `NotificationChannel` | InApp, Email, SMS, Push |
| `NotificationTarget` | User, Role, Tenant, Broadcast |

---

## Application Layer

### Service Interface

```csharp
// Core.Application/Abstractions/INotificationService.cs
public interface INotificationService
{
    Task SendAsync(
        string title, string body, NotificationType type, NotificationTarget target,
        Guid? userId = null, Guid? tenantId = null,
        NotificationCategory category = NotificationCategory.General,
        string? actionUrl = null, string? metadataJson = null,
        CancellationToken ct = default);

    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default);
}
```

### SCRIPE Commands

| Command | Description |
|---------|-------------|
| `SendNotificationCommand` | Send to user (with all fields) |
| `MarkAsReadCommand` | Mark single notification as read |
| `MarkAllAsReadCommand` | Batch mark-as-read for user |
| `DeleteNotificationCommand` | Delete by ID |
| `UpdatePreferencesCommand` | Upsert user preferences |

### SCRIPE Queries

| Query | Response |
|-------|----------|
| `GetNotificationsQuery` | `NotificationListResponse` (paginated, filtered by isRead/category) |
| `GetUnreadCountQuery` | `UnreadCountResponse` (for bell badge) |
| `GetPreferencesQuery` | `IReadOnlyList<NotificationPreferenceResponse>` |

### DTOs (`Core.Application/DTOs/NotificationDTOs.cs`)

7 DTOs: `NotificationPushDto`, `NotificationResponse`, `NotificationListResponse`, `UnreadCountResponse`, `NotificationPreferenceResponse`, `SendNotificationRequest`, `UpdatePreferencesRequest` + `PreferenceItem`.

---

## Infrastructure Layer

### NotificationService (`Core.Infrastructure/Services/NotificationService.cs`)

**Behavior**: Persist notification to DB → Push via SignalR → Update unread count.

- Uses `IServiceScopeFactory` for scoped `INotificationDbContext` (same pattern as `AuditService`)
- Only `NotificationTarget.User` is currently implemented
- Role/Tenant/Broadcast targeting: enum values defined, implementation deferred

### NotificationHub (`Core.Infrastructure/Hubs/NotificationHub.cs`)

- **Auth**: `[Authorize]` — requires valid JWT
- **Auto-group**: On connect, joins `user_{userId}` group (from `sub`/`nameid` claim)
- **Unread count**: Pushes current count immediately on connect
- **SignalR path**: `/hubs/notifications`
- **Client methods**: `ReceiveNotification(NotificationPushDto)`, `UnreadCountUpdated(int)`

### INotificationDbContext (`Core.Infrastructure/Services/INotificationDbContext.cs`)

```csharp
public interface INotificationDbContext
{
    DbSet<UserNotification> UserNotifications { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
```

Implemented by `IdentityDbContext` in `Identity.Infrastructure`.

---

## Repository Layer

**Location**: `Identity.Infrastructure/Persistence/Repositories/NotificationRepository.cs`

Two repositories in one file:

| Repository | Interface | Key Methods |
|-----------|-----------|-------------|
| `NotificationRepository` | `INotificationRepository` | `GetByUserIdAsync` (paginated+filtered), `GetByIdAsync`, `GetUnreadCountAsync`, `MarkAsReadAsync`, `MarkAllAsReadAsync`, `AddAsync`, `DeleteAsync` |
| `NotificationPreferenceRepository` | `INotificationPreferenceRepository` | `GetByUserIdAsync`, `GetByIdAsync`, `AddAsync`, `SaveChangesAsync` |

---

## API Endpoints

**Controller**: `Host/API/Controllers/NotificationsController.cs`

- `[BelongsToModule("Identity")]` — hosted by Identity service in microservice mode (where the DB lives)
- `[AdminOnly]` — requires authenticated admin user
- Uses `ICurrentUser` to scope queries to the requesting user

| Method | Route | Permission | Response |
|--------|-------|-----------|----------|
| `GET` | `/api/v1/notifications` | `notifications.view` | `NotificationListResponse` |
| `GET` | `/api/v1/notifications/unread-count` | `notifications.view` | `UnreadCountResponse` |
| `GET` | `/api/v1/notifications/preferences` | `notifications.view` | `NotificationPreferenceResponse[]` |
| `POST` | `/api/v1/notifications/send` | `notifications.create` | `204 No Content` |
| `PATCH` | `/api/v1/notifications/{id}/read` | `notifications.update` | `204 No Content` |
| `PATCH` | `/api/v1/notifications/read-all` | `notifications.update` | `204 No Content` |
| `DELETE` | `/api/v1/notifications/{id}` | `notifications.delete` | `204 No Content` |
| `PUT` | `/api/v1/notifications/preferences` | `notifications.update` | `204 No Content` |

---

## DI Registration

| Service | Implementation | Location |
|---------|---------------|----------|
| `INotificationService` | `NotificationService` | `Core.Infrastructure/DependencyInjection.cs` |
| `INotificationRepository` | `NotificationRepository` | `Identity.Infrastructure/DependencyInjection.cs` |
| `INotificationPreferenceRepository` | `NotificationPreferenceRepository` | `Identity.Infrastructure/DependencyInjection.cs` |
| `INotificationDbContext` | `IdentityDbContext` | `Identity.Infrastructure/DependencyInjection.cs` |
| `NotificationHub` | — | `Host/API/Extensions/SignalRConfiguration.cs` (`/hubs/notifications`) |

---

## Usage Example

### Sending a notification from any module handler:

```csharp
public class CreateInvoiceCommandHandler : ICommandHandler<CreateInvoiceCommand, string>
{
    private readonly INotificationService _notifications;

    public async Task<Result<string>> Handle(CreateInvoiceCommand request, CancellationToken ct)
    {
        // ... create invoice ...

        await _notifications.SendAsync(
            title: "New Invoice Created",
            body: $"Invoice #{invoice.Number} for {invoice.Amount:C} has been created.",
            type: NotificationType.Success,
            target: NotificationTarget.User,
            userId: invoice.AssignedToUserId,
            category: NotificationCategory.Activity,
            actionUrl: $"/invoices/{invoice.Id}",
            ct: ct
        );

        return Result.Success(invoice.Id.ToString());
    }
}
```

---

## Future Enhancements (🔮)

| Feature | Status | Notes |
|---------|--------|-------|
| Email/SMS/Push channels | Enum defined | Implement `INotificationChannel` per channel |
| DB notification templates | Planned | `NotificationTemplate` entity with `{{placeholders}}` |
| Scheduled notifications | Planned | Background worker + `ScheduledAt` column |
| Role/Tenant/Broadcast targeting | Enum defined | Expand `NotificationService.SendAsync()` |
| Notification analytics | Planned | Admin dashboard widget |
