using AstraFlow.Mediator;
using Core.Application.Common;

namespace Communication.Application.Commands.Send;

public sealed record SendEmailCommand(
    string Recipient,
    string Subject,
    string Body,
    string? SenderRole = null,
    string? TemplateName = null,
    Dictionary<string, string>? TemplateData = null,
    string? CorrelationId = null
) : ICommand<Guid>;
