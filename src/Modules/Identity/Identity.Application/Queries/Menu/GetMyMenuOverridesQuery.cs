using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Core.Application.Common;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get all menu overrides for the current authenticated admin.
/// Returns overrides across all scopes (User, Tenant, TenantAndChildren).
/// </summary>
public sealed record GetMyMenuOverridesQuery() : IRequest<Result<IReadOnlyList<MenuOverrideDto>>>;
