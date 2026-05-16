using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Assign role to admin command
/// </summary>
public sealed record AssignRoleToAdminCommand(
    string AdminId, // Encrypted
    string RoleId, // Encrypted
    string? TenantId, // Encrypted, null = global
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
) : IRequest<Result<bool>>;
