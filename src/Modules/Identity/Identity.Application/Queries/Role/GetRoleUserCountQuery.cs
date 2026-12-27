using Core.Application.Common;

namespace Identity.Application.Queries.Role;

/// <summary>Get count of users assigned to a role.</summary>
public sealed record GetRoleUserCountQuery(string Id) : IQuery<Result<int>>;
