using Core.Application.Messaging;

namespace Identity.Application.Commands.Permission;

/// <summary>
/// Create permission command - Allows admins to create new dynamic permissions
/// </summary>
public sealed record CreatePermissionCommand(
    string Resource,
    string Action,
    string? Description,
    string? Category,
    string DefaultScope = "own_site",
    int DisplayOrder = 0
) : ICommand<string>;
