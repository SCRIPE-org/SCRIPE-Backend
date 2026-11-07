using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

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
) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
