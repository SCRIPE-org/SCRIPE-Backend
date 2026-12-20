using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Given an email address, discover all tenants this admin belongs to.
/// Used by the workspace picker on the login page for multi-tenant users.
/// </summary>
public sealed record DiscoverWorkspacesQuery(string Email)
    : IQuery<Result<DiscoverWorkspacesResponse>>,
        IPreAuthRlsRequest;
