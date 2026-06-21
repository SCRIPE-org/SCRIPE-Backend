using Identity.Application.DTOs.Role;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter
/// </summary>
public sealed record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter) : ICommand<int>;
