using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Command to delete data inventory.
/// </summary>
public sealed record DeleteDataInventoryCommand(Guid Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["DataInventory:"];
}
