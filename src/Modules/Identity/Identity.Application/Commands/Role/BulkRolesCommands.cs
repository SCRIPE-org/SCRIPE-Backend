using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete roles by IDs
/// </summary>
public sealed record BulkDeleteRolesCommand(List<Guid> Ids) : ICommand<int>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
