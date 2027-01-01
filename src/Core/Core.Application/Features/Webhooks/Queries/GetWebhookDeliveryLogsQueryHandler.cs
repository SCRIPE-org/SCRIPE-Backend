using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DELIVERY LOGS (enhanced with EventDeliveryId, Status fields)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetWebhookDeliveryLogsQueryHandler type.
/// </summary>
public sealed class GetWebhookDeliveryLogsQueryHandler
    : IRequestHandler<GetWebhookDeliveryLogsQuery, Result<WebhookDeliveryLogListResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetWebhookDeliveryLogsQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<WebhookDeliveryLogListResponse>> Handle(
        GetWebhookDeliveryLogsQuery request,
        CancellationToken cancellationToken
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure<WebhookDeliveryLogListResponse>(
                Error.Validation(
                    "Webhook.InvalidId",
                    _l["entity.invalidId", new { entity = _l.Entity("webhook") }]
                )
            );

        // Tenant isolation: verify the subscription belongs to the caller
        var sub = await _repo.GetByIdAsync(subId.Value, cancellationToken);
        if (
            sub is null
            || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure<WebhookDeliveryLogListResponse>(
                Error.NotFound("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var (items, total) = await _repo.GetDeliveryLogsAsync(
            subId.Value,
            request.Page,
            request.PageSize,
            request.IsSuccess,
            request.Status,
            cancellationToken
        );

        var mapped = items
            .Select(log => new WebhookDeliveryLogResponse(
                Id: _idEncryption.Encrypt(log.Id),
                EventDeliveryId: _idEncryption.Encrypt(log.EventDeliveryId),
                EventType: log.EventType,
                RequestUrl: log.RequestUrl,
                RequestHeaders: log.RequestHeaders,
                PayloadJson: log.PayloadJson.Length > 512
                    ? log.PayloadJson[..512] + "...[truncated]"
                    : log.PayloadJson,
                HttpStatusCode: log.HttpStatusCode,
                ResponseBody: log.ResponseBody?.Length > 512
                    ? log.ResponseBody[..512] + "...[truncated]"
                    : log.ResponseBody,
                ErrorMessage: log.ErrorMessage,
                Status: log.Status.ToString(),
                NextRetryAt: log.NextRetryAt,
                MaxAttempts: log.MaxAttempts,
                AttemptNumber: log.AttemptNumber,
                LatencyMs: Math.Round(log.LatencyMs, 1),
                IsSuccess: log.IsSuccess,
                CreatedAt: log.CreatedAt
            ))
            .ToList();

        return Result.Success(
            new WebhookDeliveryLogListResponse(
                Items: mapped,
                TotalCount: total,
                Page: request.Page,
                PageSize: request.PageSize
            )
        );
    }
}
