using MediatR;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete roles by IDs
/// </summary>
public record BulkDeleteRolesCommand(List<Guid> Ids) : IRequest<int>;
