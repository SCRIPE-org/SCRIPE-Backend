using Identity.Application.DTOs.Role;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter
/// </summary>
public record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter) : ICommand<int>;
