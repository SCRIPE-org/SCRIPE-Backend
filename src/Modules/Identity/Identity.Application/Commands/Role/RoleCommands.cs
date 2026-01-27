using Core.Application.Messaging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Update role command
/// </summary>
public sealed record UpdateRoleCommand(string Id, string Name, string? Description, int Priority)
    : ICommand;

/// <summary>
/// Delete role command
/// </summary>
public sealed record DeleteRoleCommand(string Id) : ICommand;

/// <summary>
/// Remove permission from role command
/// </summary>
public sealed record RemovePermissionFromRoleCommand(string RoleId, string PermissionId) : ICommand;
