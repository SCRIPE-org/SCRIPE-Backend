using Core.Application.Abstractions;

namespace Compliance.Application.Commands.DataInventory;

public record DeleteDataInventoryCommand(Guid Id) : ICommand;
