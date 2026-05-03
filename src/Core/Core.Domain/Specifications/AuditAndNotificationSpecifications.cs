using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Domain.Specifications;

// ─── AuditLog ───────────────────────────────────────────────────

/// <summary>
/// Filters audit logs by timestamp (on or after).
/// Replaces: .Where(a => a.Timestamp >= since)
/// </summary>
public sealed class AuditByTimestampSpec : Specification<AuditLog>
{
    private readonly DateTime _since;

    public AuditByTimestampSpec(DateTime since) => _since = since;

    public override Expression<Func<AuditLog, bool>> ToExpression() => a => a.Timestamp >= _since;
}

/// <summary>
/// Filters audit logs by timestamp range.
/// Replaces: .Where(a => a.Timestamp >= from && a.Timestamp <= to)
/// </summary>
public sealed class AuditByTimestampRangeSpec : Specification<AuditLog>
{
    private readonly DateTime _from;
    private readonly DateTime _to;

    public AuditByTimestampRangeSpec(DateTime from, DateTime to)
    {
        _from = from;
        _to = to;
    }

    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a => a.Timestamp >= _from && a.Timestamp <= _to;
}

/// <summary>
/// Filters audit logs by event type(s).
/// Replaces: .Where(a => eventTypes.Contains(a.EventType))
/// </summary>
public sealed class AuditByEventTypeSpec : Specification<AuditLog>
{
    private readonly HashSet<string> _eventTypes;

    public AuditByEventTypeSpec(IEnumerable<string> eventTypes) =>
        _eventTypes = eventTypes.ToHashSet();

    public AuditByEventTypeSpec(params string[] eventTypes) => _eventTypes = eventTypes.ToHashSet();

    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a => _eventTypes.Contains(a.EventType);
}

/// <summary>
/// Search audit logs by username, entity type, or correlation ID.
/// </summary>
public sealed class AuditSearchSpec : Specification<AuditLog>
{
    private readonly string _search;

    public AuditSearchSpec(string search) => _search = search.ToLowerInvariant();

    // Keep ToLower().Contains(...) inside the expression tree for EF provider translation.
    // StringComparison overloads and ToLowerInvariant can fail translation on some providers.
#pragma warning disable CA1304, CA1311, CA1862
    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a =>
            (a.Username != null && a.Username.ToLower().Contains(_search))
            || (a.EntityType != null && a.EntityType.ToLower().Contains(_search))
            || (a.CorrelationId != null && a.CorrelationId.ToLower().Contains(_search))
            || (a.Endpoint != null && a.Endpoint.ToLower().Contains(_search));
#pragma warning restore CA1304, CA1311, CA1862
}

/// <summary>
/// Filters audit logs by tenant scope (accessible tenant IDs).
/// Replaces: .Where(a => a.TenantId.HasValue && tenantIds.Contains(a.TenantId.Value))
/// </summary>
public sealed class AuditByTenantScopeSpec : Specification<AuditLog>
{
    private readonly HashSet<Guid> _tenantIds;

    public AuditByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a => a.TenantId.HasValue && _tenantIds.Contains(a.TenantId.Value);
}

/// <summary>
/// Filters audit logs by user ID.
/// Replaces: .Where(a => a.UserId == userId)
/// </summary>
public sealed class AuditByUserSpec : Specification<AuditLog>
{
    private readonly Guid _userId;

    public AuditByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<AuditLog, bool>> ToExpression() => a => a.UserId == _userId;
}

/// <summary>
/// Filters audit logs for failed login attempts with IP addresses.
/// Replaces: .Where(a => a.EventType == "LoginFailed" && a.IpAddress != null)
/// </summary>
public sealed class FailedLoginSpec : Specification<AuditLog>
{
    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a => a.EventType == AuditEventTypes.LoginFailed && a.IpAddress != null;
}

/// <summary>
/// Filters audit logs for security-related event types.
/// </summary>
public sealed class SecurityEventSpec : Specification<AuditLog>
{
    private static readonly HashSet<string> SecurityEventTypes = new()
    {
        AuditEventTypes.Login,
        AuditEventTypes.LoginFailed,
        AuditEventTypes.Logout,
        AuditEventTypes.AccessDenied,
        AuditEventTypes.PasswordChange,
        AuditEventTypes.AccountLocked,
        AuditEventTypes.AccountUnlocked,
        AuditEventTypes.TwoFactorEnabled,
        AuditEventTypes.TwoFactorDisabled,
        AuditEventTypes.SessionRevoked,
        AuditEventTypes.PrivilegeEscalationAttempt,
        AuditEventTypes.PasswordReset,
    };

    public override Expression<Func<AuditLog, bool>> ToExpression() =>
        a => SecurityEventTypes.Contains(a.EventType);
}

// ─── UserNotification ───────────────────────────────────────────

/// <summary>
/// Filters notifications by user ID.
/// Replaces: .Where(n => n.UserId == userId)
/// </summary>
public sealed class NotificationByUserSpec : Specification<UserNotification>
{
    private readonly Guid _userId;

    public NotificationByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<UserNotification, bool>> ToExpression() =>
        n => n.UserId == _userId;
}

/// <summary>
/// Filters unread notifications for a user.
/// Replaces: .Where(n => n.UserId == userId && !n.IsRead)
/// </summary>
public sealed class UnreadNotificationSpec : Specification<UserNotification>
{
    private readonly Guid _userId;

    public UnreadNotificationSpec(Guid userId) => _userId = userId;

    public override Expression<Func<UserNotification, bool>> ToExpression() =>
        n => n.UserId == _userId && !n.IsRead;
}

/// <summary>
/// Filters notification preferences by user ID.
/// Replaces: .Where(p => p.UserId == userId)
/// </summary>
public sealed class NotificationPreferenceByUserSpec : Specification<NotificationPreference>
{
    private readonly Guid _userId;

    public NotificationPreferenceByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<NotificationPreference, bool>> ToExpression() =>
        p => p.UserId == _userId;
}

// ─── MessageTemplate ────────────────────────────────────────────

/// <summary>
/// Search message templates by key or name.
/// </summary>
public sealed class MessageTemplateSearchSpec : Specification<MessageTemplate>
{
    private readonly string _search;

    public MessageTemplateSearchSpec(string search) => _search = search.ToLowerInvariant();

    // Keep ToLower().Contains(...) inside the expression tree for EF provider translation.
    // StringComparison overloads and ToLowerInvariant can fail translation on some providers.
#pragma warning disable CA1304, CA1311, CA1862
    public override Expression<Func<MessageTemplate, bool>> ToExpression() =>
        t =>
            t.Key.ToLower().Contains(_search)
            || (t.Subject != null && t.Subject.ToLower().Contains(_search))
            || (t.Description != null && t.Description.ToLower().Contains(_search));
#pragma warning restore CA1304, CA1311, CA1862
}
