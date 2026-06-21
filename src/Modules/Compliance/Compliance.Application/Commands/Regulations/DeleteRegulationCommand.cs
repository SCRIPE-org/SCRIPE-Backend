using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

public sealed record DeleteRegulationCommand(Guid Id) : ICommand;
