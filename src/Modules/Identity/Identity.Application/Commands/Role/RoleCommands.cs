using Core.Application.Messaging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Update role command
/// </summary>
public sealed record UpdateRoleCommand(
    string Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int Priority
) : ICommand;

/// <summary>
/// Delete role command
/// </summary>
/// <param name="Id">Encrypted role ID to delete</param>
/// <param name="FallbackRoleId">Optional encrypted role ID to transfer admins to before deletion</param>
public sealed record DeleteRoleCommand(string Id, string? FallbackRoleId = null) : ICommand;

/// <summary>
/// Remove permission from role command
/// </summary>
public sealed record RemovePermissionFromRoleCommand(string RoleId, string PermissionId) : ICommand;
