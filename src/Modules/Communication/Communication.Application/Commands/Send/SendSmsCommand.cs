using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;

namespace Communication.Application.Commands.Send;

public sealed record SendSmsCommand(
    string PhoneNumber,
    string Message,
    string? CorrelationId = null
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.Enabled";
}
