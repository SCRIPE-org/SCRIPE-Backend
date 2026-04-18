using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// ═══════════════════════════════════════════════════════════════
//  LIST
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookSubscriptionsQueryHandler
    : IQueryHandler<GetWebhookSubscriptionsQuery, WebhookSubscriptionListResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetWebhookSubscriptionsQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookSubscriptionListResponse>> Handle(
        GetWebhookSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        // Scope visibility: Super Admins see all, Tenant Admins see only their tenant's webhooks
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var (items, total) = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            scopeTenantId,
            ct
        );

        var mapped = items
            .Select(sub => new WebhookSubscriptionListItem(
                Id: _idEncryption.Encrypt(sub.Id),
                Scope: CreateWebhookSubscriptionCommandHandler.GetScope(sub),
                TenantName: null, // Could be resolved if needed
                IncludeChildren: sub.IncludeChildren,
                Url: sub.Url,
                Description: sub.Description,
                Events: sub.Events,
                IsActive: sub.IsActive,
                LastDeliveryAt: sub.LastDeliveryAt,
                LastDeliveryStatus: sub.LastDeliveryStatus,
                TotalDeliveries: sub.TotalDeliveries,
                SuccessfulDeliveries: sub.SuccessfulDeliveries,
                FailedDeliveries: sub.FailedDeliveries,
                SuccessRate: sub.TotalDeliveries > 0
                    ? Math.Round((double)sub.SuccessfulDeliveries / sub.TotalDeliveries * 100, 1)
                    : 0
            ))
            .ToList();

        return Result.Success(
            new WebhookSubscriptionListResponse(
                Items: mapped,
                TotalCount: total,
                Page: request.Page,
                PageSize: request.PageSize
            )
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  DETAIL
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookSubscriptionByIdQueryHandler
    : IQueryHandler<GetWebhookSubscriptionByIdQuery, WebhookSubscriptionResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetWebhookSubscriptionByIdQueryHandler(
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

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        GetWebhookSubscriptionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        return Result.Success(
            Commands.CreateWebhookSubscriptionCommandHandler.MapToResponseWithSecret(sub, _idEncryption)
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  DELIVERY LOGS (enhanced with EventDeliveryId, Status fields)
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookDeliveryLogsQueryHandler
    : IQueryHandler<GetWebhookDeliveryLogsQuery, WebhookDeliveryLogListResponse>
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
        CancellationToken ct
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure<WebhookDeliveryLogListResponse>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        // Tenant isolation: verify the subscription belongs to the caller
        var sub = await _repo.GetByIdAsync(subId.Value, ct);
        if (sub is null || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<WebhookDeliveryLogListResponse>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var (items, total) = await _repo.GetDeliveryLogsAsync(
            subId.Value,
            request.Page,
            request.PageSize,
            request.IsSuccess,
            request.Status,
            ct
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

// ═══════════════════════════════════════════════════════════════
//  AVAILABLE EVENT TYPES (with billing events)
// ═══════════════════════════════════════════════════════════════

public sealed class GetAvailableWebhookEventsQueryHandler
    : IQueryHandler<GetAvailableWebhookEventsQuery, IReadOnlyList<WebhookEventTypeItem>>
{
    private readonly IWebhookEventRegistry _registry;

    public GetAvailableWebhookEventsQueryHandler(IWebhookEventRegistry registry)
    {
        _registry = registry;
    }

    public Task<Result<IReadOnlyList<WebhookEventTypeItem>>> Handle(
        GetAvailableWebhookEventsQuery request,
        CancellationToken ct
    )
    {
        return Task.FromResult(Result.Success(_registry.GetAll()));
    }
}

// ═══════════════════════════════════════════════════════════════
//  ANALYTICS
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookAnalyticsQueryHandler
    : IQueryHandler<GetWebhookAnalyticsQuery, WebhookAnalyticsResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetWebhookAnalyticsQueryHandler(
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

    public async Task<Result<WebhookAnalyticsResponse>> Handle(
        GetWebhookAnalyticsQuery request,
        CancellationToken ct
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure<WebhookAnalyticsResponse>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(subId.Value, ct);
        if (sub is null || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<WebhookAnalyticsResponse>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var toDate = DateTime.UtcNow;
        var fromDate = toDate.AddDays(-request.Days);

        var summary = await _repo.GetAnalyticsSummaryAsync(subId.Value, ct);
        var dailyStats = await _repo.GetDailyStatsAsync(subId.Value, fromDate, toDate, ct);

        var successRate = summary.TotalEvents > 0
            ? Math.Round((double)summary.DeliveredEvents / summary.TotalEvents * 100, 1)
            : 0;

        return Result.Success(new WebhookAnalyticsResponse(
            SuccessRate: successRate,
            AvgLatencyMs: Math.Round(summary.AvgLatencyMs, 1),
            P95LatencyMs: Math.Round(summary.P95LatencyMs, 1),
            TotalEvents: summary.TotalEvents,
            DeliveredEvents: summary.DeliveredEvents,
            FailedEvents: summary.FailedEvents,
            DeadLetteredCount: summary.DeadLetteredCount,
            RetryingCount: summary.RetryingCount,
            DailyStats: dailyStats
                .Select(d => new DailyDeliveryStatsDto(
                    Date: d.Date.ToString("yyyy-MM-dd"),
                    Total: d.Total,
                    Delivered: d.Delivered,
                    Failed: d.Failed,
                    AvgLatencyMs: Math.Round(d.AvgLatencyMs, 1)
                ))
                .ToList()
        ));
    }
}

// ═══════════════════════════════════════════════════════════════
//  DEAD LETTERS
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookDeadLettersQueryHandler
    : IQueryHandler<GetWebhookDeadLettersQuery, WebhookDeliveryLogListResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetWebhookDeadLettersQueryHandler(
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
        GetWebhookDeadLettersQuery request,
        CancellationToken ct
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure<WebhookDeliveryLogListResponse>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        // Tenant isolation: verify the subscription belongs to the caller
        var sub = await _repo.GetByIdAsync(subId.Value, ct);
        if (sub is null || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<WebhookDeliveryLogListResponse>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var (items, total) = await _repo.GetDeadLettersAsync(
            subId.Value,
            request.Page,
            request.PageSize,
            ct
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

// ═══════════════════════════════════════════════════════════════
//  HEALTH SUMMARY
// ═══════════════════════════════════════════════════════════════

public sealed class GetWebhookHealthSummaryQueryHandler
    : IQueryHandler<GetWebhookHealthSummaryQuery, WebhookHealthSummaryResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly ICurrentUser _currentUser;

    public GetWebhookHealthSummaryQueryHandler(
        IWebhookRepository repo,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookHealthSummaryResponse>> Handle(
        GetWebhookHealthSummaryQuery request,
        CancellationToken ct
    )
    {
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var summary = await _repo.GetHealthSummaryAsync(scopeTenantId, ct);

        return Result.Success(new WebhookHealthSummaryResponse(
            ActiveEndpoints: summary.ActiveEndpoints,
            DisabledEndpoints: summary.DisabledEndpoints,
            AutoDisabledEndpoints: summary.AutoDisabledEndpoints,
            SystemSuccessRate: Math.Round(summary.SystemSuccessRate, 1),
            Last24hTotal: summary.Last24hTotal,
            Last24hDelivered: summary.Last24hDelivered,
            Last24hFailed: summary.Last24hFailed,
            TotalDeadLettered: summary.TotalDeadLettered,
            TotalRetrying: summary.TotalRetrying,
            AvgLatencyMs: Math.Round(summary.AvgLatencyMs, 1)
        ));
    }
}
