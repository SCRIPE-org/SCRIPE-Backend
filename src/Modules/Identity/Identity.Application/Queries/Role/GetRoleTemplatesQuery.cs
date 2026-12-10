using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Lists tenant-agnostic enterprise role templates filtered by the active tenant's enabled Edition features.
/// </summary>
public sealed record GetRoleTemplatesQuery(string? Category = null)
    : IQuery<Result<List<RoleTemplateResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Roles.Enabled";
}
