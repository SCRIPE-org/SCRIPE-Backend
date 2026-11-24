using Core.Application.Common;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get permission categories scoped to the caller's tenant/edition context (uncached so feature overrides apply immediately).
/// </summary>
public sealed record GetPermissionCategoriesQuery() : IQuery<Result<List<string>>>;
