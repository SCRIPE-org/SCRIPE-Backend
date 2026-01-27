using Core.Application.Messaging;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Create a new tenant
/// </summary>
public sealed record CreateTenantCommand(
    string Name,
    string Code,
    string? ParentTenantId,
    string? Description,
    string? Address
) : ICommand<string>;

/// <summary>
/// Update an existing tenant
/// </summary>
public sealed record UpdateTenantCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive
) : ICommand;

/// <summary>
/// Delete a tenant (soft delete)
/// </summary>
public sealed record DeleteTenantCommand(string Id) : ICommand;
