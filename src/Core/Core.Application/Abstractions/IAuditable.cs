namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for commands that should be automatically audit-logged
/// by the AuditBehavior MediatR pipeline.
///
/// Commands that already have custom audit logic (Login, 2FA, Impersonate, Transfer)
/// should NOT implement this interface to avoid double-logging.
/// </summary>
public interface IAuditedCommand
{
    /// <summary>
    /// The audit event type (e.g., "Create", "Update", "Delete", "RoleAssigned").
    /// Use constants from <see cref="Core.Domain.Entities.AuditEventTypes"/>.
    /// </summary>
    string AuditEventType { get; }

    /// <summary>
    /// The entity type being affected (e.g., "Admin", "Role", "Tenant").
    /// </summary>
    string AuditEntityType { get; }

    /// <summary>
    /// Optional entity ID (encrypted). Override in commands that target a specific entity.
    /// </summary>
    string? AuditEntityId => null;
}
