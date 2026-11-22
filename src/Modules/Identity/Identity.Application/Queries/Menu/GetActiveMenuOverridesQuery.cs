using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get all menu overrides for the current authenticated admin.
/// Returns overrides across all scopes (User, Tenant, TenantAndChildren).
/// </summary>
public sealed record GetActiveMenuOverridesQuery() : IQuery<Result<IReadOnlyList<MenuOverrideDto>>>;
