using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Query criteria record used to fetch records for get enabled identity providers query.
/// Contains fields such as TenantId, IsAdminFlow, Mode.
/// </summary>
public sealed record GetEnabledIdentityProvidersQuery(
    Guid? TenantId,
    bool IsAdminFlow,
    string Mode = "inherit"
) : IQuery<Result<IReadOnlyList<EnabledIdentityProviderDto>>>,
    IPreAuthRlsRequest;
