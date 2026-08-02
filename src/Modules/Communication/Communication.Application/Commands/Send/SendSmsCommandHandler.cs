using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Communication.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Enums;
using Communication.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Send;

public sealed class SendSmsCommandHandler : IRequestHandler<SendSmsCommand, Result<Guid>>
{
    private readonly ISmsSender _smsSender;
    private readonly ISentSmsLogRepository _messageLogRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<SendSmsCommandHandler> _logger;

    public SendSmsCommandHandler(
        ISmsSender smsSender,
        ISentSmsLogRepository messageLogRepository,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<SendSmsCommandHandler> logger)
    {
        _smsSender = smsSender;
        _messageLogRepository = messageLogRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(SendSmsCommand request, CancellationToken ct)
    {
        var log = new SentSmsLog
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            PhoneNumber = request.PhoneNumber,
            Message = request.Message,
            DeliveryStatus = Communication.Domain.Enums.DeliveryStatus.Pending,
            SentAt = DateTime.UtcNow,
            CorrelationId = request.CorrelationId
        };

        await _messageLogRepository.AddAsync(log, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        try
        {
            await _smsSender.SendSmsAsync(request.PhoneNumber, request.Message, ct);
            log.DeliveryStatus = Communication.Domain.Enums.DeliveryStatus.Sent;
            log.DeliveredAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS to {Recipient}", request.PhoneNumber);
            log.DeliveryStatus = Communication.Domain.Enums.DeliveryStatus.Failed;
            log.FailureReason = ex.Message;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(log.Id);
    }
}
