using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Command payload record used to execute state changes for delete data inventory command.
/// Contains fields such as Id.
/// </summary>
public sealed record DeleteDataInventoryCommand(Guid Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["DataInventory:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
