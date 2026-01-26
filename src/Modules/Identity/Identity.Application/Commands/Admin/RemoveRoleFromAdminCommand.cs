using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Remove role from admin command
/// </summary>
public sealed record RemoveRoleFromAdminCommand(
    string AdminId,
    string RoleId,
    string? SiteId
) : ICommand<bool>;
