using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Assign role to admin command
/// </summary>
public sealed record AssignRoleToAdminCommand(
    string AdminId,      // Encrypted
    string RoleId,       // Encrypted
    string? SiteId,      // Encrypted, null = global
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
) : ICommand<bool>;
