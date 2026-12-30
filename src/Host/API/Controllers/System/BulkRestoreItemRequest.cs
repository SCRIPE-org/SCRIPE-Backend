namespace API.Controllers;

/// <summary>
/// Request item describing a soft-deleted entity to restore in a bulk operation.
/// </summary>
/// <param name="EntityType">The deleted entity type (tenant, user, customeraccount, role, or usergroup).</param>
/// <param name="Id">The encrypted entity identifier.</param>
/// <param name="RestoreUsers">Whether associated group users should also be restored.</param>
public sealed record BulkRestoreItemRequest(
    string EntityType,
    string Id,
    bool RestoreUsers = false
);
