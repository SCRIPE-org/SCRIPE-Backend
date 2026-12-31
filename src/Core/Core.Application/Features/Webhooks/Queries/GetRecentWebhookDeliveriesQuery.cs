using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Returns cross-endpoint recent webhook delivery attempts scoped to the caller's tenant boundary.
/// Strictly omits payloads, headers, response bodies, and raw URL query strings.
/// </summary>
public sealed record GetRecentWebhookDeliveriesQuery(
    string Status = "all",
    int Limit = 20,
    string? Environment = null
) : IQuery<Result<WebhookRecentDeliveryListResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";

    /// <summary>Dual module and sub-feature gates enforced alongside handler verification.</summary>
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.Webhooks.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetRecentWebhookDeliveriesQuery"/>.
/// </summary>
public sealed class GetRecentWebhookDeliveriesQueryHandler
    : IRequestHandler<GetRecentWebhookDeliveriesQuery, Result<WebhookRecentDeliveryListResponse>>
{
    private const int MinLimit = 1;
    private const int MaxLimit = 100;

    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetRecentWebhookDeliveriesQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<WebhookRecentDeliveryListResponse>> Handle(
        GetRecentWebhookDeliveriesQuery request,
        CancellationToken cancellationToken
    )
    {
        var resolvedTenantId =
            CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);
        if (!_currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue)
        {
            return Result.Failure<WebhookRecentDeliveryListResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected user or belong to a tenant to view recent deliveries."
                )
            );
        }

        if (resolvedTenantId.HasValue && _featureChecker is not null)
        {
            var moduleEnabled = await _featureChecker.IsEnabledAsync(
                resolvedTenantId.Value,
                "Integrations.Enabled",
                cancellationToken
            );
            var webhooksEnabled = await _featureChecker.IsEnabledAsync(
                resolvedTenantId.Value,
                "Integrations.Webhooks.Enabled",
                cancellationToken
            );
            if (!moduleEnabled || !webhooksEnabled)
            {
                return Result.Failure<WebhookRecentDeliveryListResponse>(
                    Error.Forbidden(
                        "Feature.Disabled",
                        "Webhooks feature is not enabled for this tenant."
                    )
                );
            }
        }

        var normalizedStatus = string.IsNullOrWhiteSpace(request.Status)
            ? "all"
            : request.Status.Trim().ToLowerInvariant();
        if (normalizedStatus is not ("all" or "failed" or "retrying"))
        {
            return Result.Failure<WebhookRecentDeliveryListResponse>(
                Error.Validation(
                    "Webhook.InvalidDeliveryStatus",
                    "Status must be all, failed, or retrying."
                )
            );
        }

        WebhookEnvironment? environmentFilter = null;
        if (request.Environment is not null)
        {
            if (!WebhookEnvironmentExtensions.TryParseStrict(request.Environment, out var env))
            {
                return Result.Failure<WebhookRecentDeliveryListResponse>(
                    Error.Validation(
                        "Webhook.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }

            environmentFilter = env;
        }

        var limit = Math.Clamp(request.Limit, MinLimit, MaxLimit);
        Guid? scopeTenantId =
            _currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue
                ? null
                : resolvedTenantId;

        var restrictedFields = await WebhookDashboardMetricsHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            _currentUser,
            cancellationToken
        );
        var hideName = WebhookDashboardMetricsHelper.IsRestricted(restrictedFields, "name");
        var hideUrl = WebhookDashboardMetricsHelper.IsRestricted(restrictedFields, "url");
        var hideEvents = WebhookDashboardMetricsHelper.IsRestricted(restrictedFields, "events");
        var hideTotal = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "totalDeliveries"
        );
        if (hideTotal)
        {
            return Result.Success(new WebhookRecentDeliveryListResponse([], 0));
        }

        var (rows, totalCount) = await _repo.GetRecentDeliveriesAsync(
            scopeTenantId,
            normalizedStatus,
            limit,
            environmentFilter,
            cancellationToken
        );

        var items = rows.Select(row => new WebhookRecentDeliveryDto(
                Id: _idEncryption.Encrypt(row.Id),
                SubscriptionId: _idEncryption.Encrypt(row.SubscriptionId),
                EndpointName: hideName ? null : row.EndpointName,
                EndpointUrlHost: hideUrl
                    ? string.Empty
                    : WebhookDashboardMetricsHelper.BuildSafeOrigin(row.RequestUrl),
                EventType: hideEvents ? string.Empty : row.EventType,
                Status: row.Status.ToString(),
                HttpStatusCode: row.HttpStatusCode,
                AttemptNumber: row.AttemptNumber,
                MaxAttempts: row.MaxAttempts,
                LatencyMs: Math.Round(row.LatencyMs, 1),
                IsSuccess: row.IsSuccess,
                ErrorMessage: hideUrl ? null : row.ErrorMessage,
                CreatedAt: row.CreatedAt
            ))
            .ToList();

        return Result.Success(new WebhookRecentDeliveryListResponse(items, totalCount));
    }
}
