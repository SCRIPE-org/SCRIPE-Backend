using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Communication.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Send;

public sealed class SendEmailCommandHandler : IRequestHandler<SendEmailCommand, Result<Guid>>
{
    private readonly IEmailSender _emailSender;
    private readonly ISentEmailLogRepository _messageLogRepository;
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly IDeliveryAttemptRepository _deliveryAttemptRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<SendEmailCommandHandler> _logger;

    public SendEmailCommandHandler(
        IEmailSender emailSender,
        ISentEmailLogRepository messageLogRepository,
        IMessageTemplateRepository templateRepository,
        IDeliveryAttemptRepository deliveryAttemptRepository,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<SendEmailCommandHandler> logger)
    {
        _emailSender = emailSender;
        _messageLogRepository = messageLogRepository;
        _templateRepository = templateRepository;
        _deliveryAttemptRepository = deliveryAttemptRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(SendEmailCommand request, CancellationToken ct)
    {
        // 1. Determine Sender Role & Subject/Body
        var senderRole = EmailSenderRole.Auth;
        if (!string.IsNullOrWhiteSpace(request.SenderRole) && Enum.TryParse<EmailSenderRole>(request.SenderRole, true, out var role))
        {
            senderRole = role;
        }

        string subject = request.Subject;
        string body = request.Body;
        string? templateKey = null;

        // 2. Render Template if applicable
        if (!string.IsNullOrWhiteSpace(request.TemplateName))
        {
            templateKey = request.TemplateName;
            // Lookup in DB (scope to current tenant or system)
            var template = await _templateRepository.GetByKeyAsync(request.TemplateName, "en", null, ct);
            if (template != null)
            {
                subject = template.Subject ?? subject;
                body = template.Body ?? body;

                // Interpolate variables
                if (request.TemplateData != null)
                {
                    foreach (var kvp in request.TemplateData)
                    {
                        subject = subject.Replace($"{{{{{kvp.Key}}}}}", kvp.Value);
                        body = body.Replace($"{{{{{kvp.Key}}}}}", kvp.Value);
                    }
                }
            }
        }

        // 3. Log the message attempt as Pending
        var log = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            To = request.Recipient,
            Subject = subject,
            Body = body,
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = DateTime.UtcNow,
            SenderRole = senderRole,
            TemplateKey = templateKey,
            RecipientType = RecipientType.Custom
        };

        await _messageLogRepository.AddAsync(log, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // 4. Send Email via SmtpEmailSender
        var attempt = new DeliveryAttempt
        {
            Id = Guid.NewGuid(),
            SentEmailLogId = log.Id,
            AttemptNumber = 1,
            AttemptedAt = DateTime.UtcNow
        };

        try
        {
            var sender = _emailSender.ForRole(senderRole);
            if (!string.IsNullOrWhiteSpace(request.TemplateName) && templateKey != null)
            {
                // Fallback to hardcoded templates in SmtpEmailSender
                await sender.SendTemplatedEmailAsync(request.Recipient, request.TemplateName, request.TemplateData ?? new(), ct);
            }
            else
            {
                await sender.SendEmailAsync(request.Recipient, subject, body, ct);
            }

            log.Status = EmailDeliveryStatus.Sent;
            log.SentAt = DateTime.UtcNow;
            attempt.IsSuccessful = true;
            attempt.ResultCode = "200";
            attempt.ResultMessage = "Success";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {Recipient}", request.Recipient);
            log.Status = EmailDeliveryStatus.Failed;
            log.ErrorMessage = ex.Message;
            attempt.IsSuccessful = false;
            attempt.ResultCode = "500";
            attempt.ResultMessage = ex.Message;
        }

        await _deliveryAttemptRepository.AddAsync(attempt, ct);
        await _messageLogRepository.UpdateAsync(log, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(log.Id);
    }
}
