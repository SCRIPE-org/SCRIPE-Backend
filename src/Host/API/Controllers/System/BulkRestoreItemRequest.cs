namespace API.Controllers;

/// <summary>
/// Request item describing a soft-deleted entity to restore in a bulk operation.
/// </summary>
/// <param name="EntityType">The deleted entity type (tenant, admin, user, or role).</param>
/// <param name="Id">The encrypted entity identifier.</param>
/// <param name="RestoreAdmins">Whether associated tenant administrators should also be restored.</param>
public sealed record BulkRestoreItemRequest(
    string EntityType,
    string Id,
    bool RestoreAdmins = false
);
