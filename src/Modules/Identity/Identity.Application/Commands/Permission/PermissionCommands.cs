using Core.Application.Messaging;

namespace Identity.Application.Commands.Permission;

/// <summary>
/// Update permission command
/// </summary>
public sealed record UpdatePermissionCommand(
    string Id,
    string? Description,
    string? Category,
    string? DefaultScope,
    int? DisplayOrder
) : ICommand;

/// <summary>
/// Delete permission command
/// </summary>
public sealed record DeletePermissionCommand(string Id) : ICommand;
