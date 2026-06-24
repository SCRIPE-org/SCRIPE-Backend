using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;

namespace Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

/// <summary>
/// Update per-tenant commission rate override (null to clear and use edition/global).
/// </summary>
public sealed record UpdateTenantCommissionRateCommand(
    string TenantId,
    decimal? Rate
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["ConnectAccounts:"];
}
