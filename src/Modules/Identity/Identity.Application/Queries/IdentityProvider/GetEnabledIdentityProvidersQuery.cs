using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Query criteria record used to fetch records for get enabled identity providers query.
/// Contains fields such as TenantId, IsOperationalUserFlow, Mode.
/// </summary>
public sealed record GetEnabledIdentityProvidersQuery(
    Guid? TenantId,
    bool IsOperationalUserFlow,
    string Mode = "inherit"
) : IQuery<Result<IReadOnlyList<EnabledIdentityProviderDto>>>, IPreAuthRlsRequest;
