using Identity.Application.DTOs.Role;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter
/// </summary>
public record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter) : ICommand<int>;
