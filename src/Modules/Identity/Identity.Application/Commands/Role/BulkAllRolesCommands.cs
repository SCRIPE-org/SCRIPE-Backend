using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter
/// </summary>
public sealed record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
