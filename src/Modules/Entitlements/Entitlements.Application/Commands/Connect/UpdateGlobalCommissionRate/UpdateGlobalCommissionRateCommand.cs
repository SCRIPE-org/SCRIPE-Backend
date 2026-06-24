using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;

using Core.Application.Common;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Update the global default commission rate for all tenants.
/// </summary>
public sealed record UpdateGlobalCommissionRateCommand(decimal Rate)
    : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["GlobalCommissionRate:"];
}
