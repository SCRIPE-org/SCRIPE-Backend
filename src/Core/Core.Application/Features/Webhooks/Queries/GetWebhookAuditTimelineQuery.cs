using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Returns redacted lifecycle audit events for a single webhook subscription.
/// Strictly omits raw old/new values, secrets, emails, user agents, and user IDs.
/// </summary>
public sealed record GetWebhookAuditTimelineQuery(string Id, int Limit = 20)
    : IQuery<Result<IReadOnlyList<WebhookAuditEventDto>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";

    /// <summary>Dual module and sub-feature gates enforced alongside handler verification.</summary>
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.Webhooks.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetWebhookAuditTimelineQuery"/>.
/// </summary>
public sealed class GetWebhookAuditTimelineQueryHandler
    : IRequestHandler<GetWebhookAuditTimelineQuery, Result<IReadOnlyList<WebhookAuditEventDto>>>
{
    private const int MinLimit = 1;
    private const int MaxLimit = 100;

    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogRepository? _auditLogRepository;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetWebhookAuditTimelineQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IAuditLogRepository? auditLogRepository = null,
        IFeatureChecker? featureChecker = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _auditLogRepository = auditLogRepository;
        _featureChecker = featureChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<WebhookAuditEventDto>>> Handle(
        GetWebhookAuditTimelineQuery request,
        CancellationToken cancellationToken
    )
    {
        var subId = _idEncryption.TryDecrypt(request.Id);
        if (subId is null || subId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<WebhookAuditEventDto>>(
                Error.NotFound("Webhook.NotFound", "Webhook subscription not found.")
            );
        }

        var sub = await _repo.GetByIdAsync(subId.Value, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
        {
            return Result.Failure<IReadOnlyList<WebhookAuditEventDto>>(
                Error.NotFound("Webhook.NotFound", "Webhook subscription not found.")
            );
        }

        var featureTenantId =
            sub.TenantId ?? CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);
        if (featureTenantId.HasValue && _featureChecker is not null)
        {
            var moduleEnabled = await _featureChecker.IsEnabledAsync(
                featureTenantId.Value,
                "Integrations.Enabled",
                cancellationToken
            );
            var webhooksEnabled = await _featureChecker.IsEnabledAsync(
                featureTenantId.Value,
                "Integrations.Webhooks.Enabled",
                cancellationToken
            );
            if (!moduleEnabled || !webhooksEnabled)
            {
                return Result.Failure<IReadOnlyList<WebhookAuditEventDto>>(
                    Error.Forbidden(
                        "Feature.Disabled",
                        "Webhooks feature is not enabled for this tenant."
                    )
                );
            }
        }

        if (_auditLogRepository is null)
            return Result.Success<IReadOnlyList<WebhookAuditEventDto>>([]);

        var limit = Math.Clamp(request.Limit, MinLimit, MaxLimit);
        // Platform-owned webhooks (TenantId == null) pass null so AuditLogRepository scopes to platform logs only.
        var auditPage = await _auditLogRepository.GetPagedAsync(
            new AuditLogFilter
            {
                TenantIds = sub.TenantId.HasValue ? [sub.TenantId.Value] : null,
                EntityTypes = [nameof(WebhookSubscription), "Webhook"],
                EntityIds = [sub.Id.ToString("D")],
                SortBy = "timestamp",
                SortDirection = "desc",
            },
            page: 1,
            pageSize: limit,
            ct: cancellationToken
        );

        var restrictedFields = await WebhookDashboardMetricsHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            _currentUser,
            cancellationToken
        );
        var hideEmail =
            WebhookDashboardMetricsHelper.IsRestricted(restrictedFields, "email")
            || WebhookDashboardMetricsHelper.IsRestricted(restrictedFields, "ownerEmail");

        var items = auditPage
            .Items.Select(log =>
            {
                var safeFields = WebhookDashboardMetricsHelper.ParseSafeChangedFields(
                    log.ChangedProperties,
                    restrictedFields
                );
                var rawActor = string.IsNullOrWhiteSpace(log.Username) ? "System" : log.Username;
                var actorName =
                    hideEmail && rawActor.Contains('@', StringComparison.Ordinal)
                        ? "User"
                        : rawActor;
                var details = safeFields.Count > 0 ? string.Join(", ", safeFields) : null;
                var summary = details is not null ? $"{log.EventType}: {details}" : log.EventType;

                return new WebhookAuditEventDto(
                    Id: _idEncryption.Encrypt(log.Id),
                    Action: log.EventType,
                    ActorName: actorName,
                    ActorInitials: WebhookDashboardMetricsHelper.BuildInitials(actorName),
                    Summary: summary,
                    OccurredAt: log.Timestamp,
                    Details: details
                );
            })
            .ToList();

        return Result.Success<IReadOnlyList<WebhookAuditEventDto>>(items);
    }
}
