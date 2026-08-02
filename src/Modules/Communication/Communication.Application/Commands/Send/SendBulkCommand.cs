using AstraFlow.Mediator;
using Core.Application.Common;
using Communication.Domain.Enums;
using Core.Application.Abstractions;

namespace Communication.Application.Commands.Send;

public sealed record SendBulkCommand(
    List<string> Recipients,
    MessageChannel Channel,
    string Subject,
    string Body,
    string? SenderRole = null,
    string? TemplateName = null,
    Dictionary<string, string>? TemplateData = null,
    string? CorrelationId = null
) : ICommand<BulkSendResponse>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.BulkEmails.Enabled";
}

public sealed record BulkSendResponse(int TotalCount, int SuccessCount, int FailureCount, List<Guid> MessageLogIds);
