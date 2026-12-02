namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request payload for <c>PUT /api/v1/roles/{id}/workspace-entries</c> replacing sparse per-workspace entry policies.
/// Passing an empty list clears all configured workspace entry rules for the role.
/// </summary>
/// <param name="Policies">Normalized workspace entry rules to persist for the role.</param>
/// <param name="RowVersion">Optional role optimistic concurrency token.</param>
public sealed record UpsertRoleWorkspaceEntriesRequest(
    IReadOnlyList<RoleWorkspaceEntryPolicyItemRequest> Policies,
    byte[]? RowVersion = null
);
