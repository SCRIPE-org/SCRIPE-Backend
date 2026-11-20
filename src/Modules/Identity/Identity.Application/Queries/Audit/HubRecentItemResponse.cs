namespace Identity.Application.Queries.Audit;

/// <summary>
/// A single recent activity item for the Hub.
/// </summary>
/// <param name="EventType">What happened: Create, Update, Delete, Login, etc.</param>
/// <param name="EntityType">Entity type: Admin, Role, Tenant, Invoice, etc.</param>
/// <param name="ModuleTag">Module that generated this event.</param>
/// <param name="Username">Username who performed the action.</param>
/// <param name="Timestamp">Timestamp (UTC).</param>
public sealed record HubRecentItemResponse(
    string EventType,
    string? EntityType,
    string? ModuleTag,
    string? Username,
    DateTime Timestamp
);
