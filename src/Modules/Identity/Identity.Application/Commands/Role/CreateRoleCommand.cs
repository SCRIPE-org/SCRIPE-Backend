using Core.Application.Messaging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command
/// </summary>
public sealed record CreateRoleCommand(
    string Name,
    string Code,
    string? Description,
    string? TenantId,
    int Priority = 0
) : ICommand<string>;
