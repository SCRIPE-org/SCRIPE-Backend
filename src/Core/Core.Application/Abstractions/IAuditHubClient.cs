namespace Core.Application.Abstractions;

/// <summary>
/// Strongly-typed SignalR client interface for the AuditHub.
/// Replaces magic string "AuditEvent" with compile-time safety.
/// </summary>
public interface IAuditHubClient
{
    /// <summary>
    /// Receives a real-time audit event notification.
    /// </summary>
    Task AuditEvent(DTOs.AuditEventDto dto);
}
