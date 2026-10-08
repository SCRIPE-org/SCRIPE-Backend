using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccount;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries.Connect.GetConnectAccount;

/// <summary>Get a tenant's Stripe Connect account status.</summary>
/// <summary>
/// Represents the GetConnectAccountQuery type.
/// </summary>
public sealed record GetConnectAccountQuery(string TenantId)
    : IQuery<Result<ConnectAccountResponse>>;
