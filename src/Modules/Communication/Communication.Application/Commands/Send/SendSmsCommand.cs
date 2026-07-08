using AstraFlow.Mediator;
using Core.Application.Common;

namespace Communication.Application.Commands.Send;

public sealed record SendSmsCommand(
    string PhoneNumber,
    string Message,
    string? CorrelationId = null
) : ICommand<Guid>;
