using Identity.Application.DTOs.Role;
using MediatR;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter
/// </summary>
public record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter) : IRequest<int>;
