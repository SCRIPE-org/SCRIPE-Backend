using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Represents a role assignment with tenant scope.
/// </summary>
public record RoleAssignmentDto(
    string RoleId,
    string? TenantId = null,
    bool InheritToChildren = true
);

/// <summary>
/// Command to sync (replace) all roles for an admin.
/// Uses "Nuke & Pave" pattern for reliable updates.
/// </summary>
public record SyncAdminRolesCommand(
    string AdminId,
    IReadOnlyList<RoleAssignmentDto> Assignments
) : ICommand<bool>;
