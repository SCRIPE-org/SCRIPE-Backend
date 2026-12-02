using Core.Application.Common;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get count of descendant tenants.</summary>
public sealed record GetTenantDescendantCountQuery(string Id) : IQuery<Result<int>>;
