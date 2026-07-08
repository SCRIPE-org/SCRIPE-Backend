namespace Communication.Application.Commands.Send;

public sealed class SendBulkCommandHandler : IRequestHandler<SendBulkCommand, Result<BulkSendResponse>>
{
    private readonly ISender _sender;

    public SendBulkCommandHandler(ISender sender)
    {
        _sender = sender;
    }

    public async Task<Result<BulkSendResponse>> Handle(SendBulkCommand request, CancellationToken ct)
    {
        var logIds = new List<Guid>();
        int successCount = 0;
        int failureCount = 0;

        foreach (var recipient in request.Recipients)
        {
            if (request.Channel == MessageChannel.Email)
            {
                var sendCmd = new SendEmailCommand(
                    recipient,
                    request.Subject,
                    request.Body,
                    request.SenderRole,
                    request.TemplateName,
                    request.TemplateData,
                    request.CorrelationId
                );

                var sendResult = await _sender.Send(sendCmd, ct);
                if (sendResult.IsSuccess)
                {
                    successCount++;
                    logIds.Add(sendResult.Value);
                }
                else
                {
                    failureCount++;
                }
            }
            else if (request.Channel == MessageChannel.SMS)
            {
                var sendCmd = new SendSmsCommand(
                    recipient,
                    request.Body,
                    request.CorrelationId
                );

                var sendResult = await _sender.Send(sendCmd, ct);
                if (sendResult.IsSuccess)
                {
                    successCount++;
                    logIds.Add(sendResult.Value);
                }
                else
                {
                    failureCount++;
                }
            }
            else
            {
                failureCount++;
            }
        }

        var response = new BulkSendResponse(request.Recipients.Count, successCount, failureCount, logIds);
        return Result<BulkSendResponse>.Success(response);
    }
}
