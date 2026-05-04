using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Regulations;

public record DeleteRegulationCommand(Guid Id) : ICommand;
