using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Remove role from admin command
/// </summary>
public sealed record RemoveRoleFromAdminCommand(string AdminId, string RoleId, string? TenantId)
    : IRequest<Result<bool>>;
