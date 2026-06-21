using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

public sealed record DeleteDataInventoryCommand(Guid Id) : ICommand;
