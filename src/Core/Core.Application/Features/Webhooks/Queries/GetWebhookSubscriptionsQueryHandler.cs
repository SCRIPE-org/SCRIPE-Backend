using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â
//  LIST
// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â

/// <summary>
/// Represents the GetWebhookSubscriptionsQueryHandler type.
/// </summary>
public sealed class GetWebhookSubscriptionsQueryHandler
    : IRequestHandler<GetWebhookSubscriptionsQuery, Result<WebhookSubscriptionListResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IUserReader? _userReader;

    public GetWebhookSubscriptionsQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IUserReader? userReader = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _userReader = userReader;
    }

    public async Task<Result<WebhookSubscriptionListResponse>> Handle(
        GetWebhookSubscriptionsQuery request,
        CancellationToken cancellationToken
    )
    {
        Guid? resolvedTenantId =
            Commands.CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);
        if (!_currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue)
            return Result.Failure<WebhookSubscriptionListResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected user or belong to a tenant to list webhooks."
                )
            );

        Core.Domain.Enums.WebhookEnvironment? environmentFilter = null;
        if (request.Environment is not null)
        {
            if (
                !Core.Domain.Enums.WebhookEnvironmentExtensions.TryParseStrict(
                    request.Environment,
                    out var parsedEnv
                )
            )
            {
                return Result.Failure<WebhookSubscriptionListResponse>(
                    Error.Validation(
                        "Webhook.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }
            environmentFilter = parsedEnv;
        }

        // Scope visibility: Un-drilled System Protected Users see all; drilled/tenant callers see only their tenant's webhooks
        Guid? scopeTenantId =
            _currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue
                ? null
                : resolvedTenantId;

        var (items, total) = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            scopeTenantId,
            cancellationToken,
            environmentFilter
        );

        var owners = await ResolveOwnersAsync(items, cancellationToken);

        var mapped = items
            .Select(sub =>
            {
                UserSummary? owner = null;
                if (sub.OwnerUserId.HasValue && sub.TenantId.HasValue)
                {
                    owners.TryGetValue((sub.TenantId.Value, sub.OwnerUserId.Value), out owner);
                }

                return new WebhookSubscriptionListItem(
                    Id: _idEncryption.Encrypt(sub.Id),
                    Scope: CreateWebhookSubscriptionCommandHandler.GetScope(sub),
                    TenantName: null, // Could be resolved if needed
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
                        : 0,
                    Name: sub.Name,
                    Environment: sub.Environment.ToString(),
                    UseCase: sub.UseCase,
                    IconKey: sub.IconKey,
                    IconColor: sub.IconColor,
                    OwnerUserId: sub.OwnerUserId.HasValue
                        ? _idEncryption.Encrypt(sub.OwnerUserId.Value)
                        : null,
                    OwnerName: owner?.Username,
                    OwnerInitials: owner is not null
                        ? WebhookMetadataAllowlist.BuildInitials(owner.Username)
                        : null,
                    TimeoutSeconds: sub.TimeoutSeconds,
                    RetryBackoffStrategy: sub.RetryBackoffStrategy.ToString(),
                    InitialRetryDelaySeconds: sub.InitialRetryDelaySeconds,
                    MaxRetryDelaySeconds: sub.MaxRetryDelaySeconds,
                    DeadLetterEnabled: sub.DeadLetterEnabled,
                    SubscribeAllEvents: sub.SubscribeAllEvents,
                    Tags: sub.Tags ?? [],
                    AlertingEnabled: sub.AlertingEnabled,
                    AlertFailureRatePercent: sub.AlertFailureRatePercent,
                    AlertWindowMinutes: sub.AlertWindowMinutes
                );
            })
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

    private async Task<Dictionary<(Guid TenantId, Guid UserId), UserSummary>> ResolveOwnersAsync(
        IReadOnlyList<Core.Domain.Entities.WebhookSubscription> items,
        CancellationToken ct
    )
    {
        var result = new Dictionary<(Guid TenantId, Guid UserId), UserSummary>();
        if (_userReader is null)
            return result;

        var distinctKeys = items
            .Where(s => s.TenantId.HasValue && s.OwnerUserId.HasValue)
            .Select(s => (TenantId: s.TenantId!.Value, UserId: s.OwnerUserId!.Value))
            .Distinct()
            .ToList();

        foreach (var (tenantId, userId) in distinctKeys)
        {
            var userResult = await _userReader.GetByIdAsync(tenantId, userId, ct);
            if (userResult.IsSuccess && userResult.Value.TenantId == tenantId)
            {
                result[(tenantId, userId)] = userResult.Value;
            }
        }

        return result;
    }
}
