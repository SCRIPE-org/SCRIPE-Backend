using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete roles by IDs
/// </summary>
public record BulkDeleteRolesCommand(List<Guid> Ids) : ICommand<int>;
