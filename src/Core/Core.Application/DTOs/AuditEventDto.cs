namespace Core.Application.DTOs;

/// <summary>
/// Lightweight DTO for real-time audit event broadcasting via SignalR.
/// Contains only non-sensitive fields — no IP, no old/new values.
/// </summary>
public sealed record AuditEventDto
{
    public Guid Id { get; init; }
    public string EventType { get; init; } = null!;
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
    public string? Username { get; init; }
    public bool IsSuccess { get; init; }
    public DateTime Timestamp { get; init; }
    public Guid? TenantId { get; init; }
}
