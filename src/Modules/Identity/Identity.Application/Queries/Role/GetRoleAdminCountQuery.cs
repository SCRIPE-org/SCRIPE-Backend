using Core.Application.Common;

namespace Identity.Application.Queries.Role;

/// <summary>Get count of admins assigned to a role.</summary>
public sealed record GetRoleAdminCountQuery(string Id) : IQuery<Result<int>>;
