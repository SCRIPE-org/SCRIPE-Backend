using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Application.Services;
using Integrations.Domain.Interfaces;
using Integrations.Domain.Services;

namespace Integrations.Application.Queries;

/// <summary>
/// Returns detailed analytics, recent activity, redacted audit timeline, principal metadata,
/// and deterministic FLS-aware security posture for a single API key.
/// </summary>
public sealed record GetApiKeyInsightsQuery(string KeyId, Guid TenantId, int Days = 30)
    : IQuery<Result<ApiKeyInsightsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";

    /// <inheritdoc />
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetApiKeyInsightsQuery"/>.
/// </summary>
public sealed class GetApiKeyInsightsQueryHandler
    : IRequestHandler<GetApiKeyInsightsQuery, Result<ApiKeyInsightsResponse>>
{
    private const int MinDays = 1;
    private const int MaxDays = 90;
    private const int MaxRecentActivity = 20;
    private const int MaxAuditTimeline = 25;

    private static readonly HashSet<string> RedactedAuditPropertyNames = new(
        [
            "Prefix",
            "KeyHash",
            "key_hash",
            "IpWhitelist",
            "ip_whitelist",
            "AllowedOrigins",
            "allowed_origins",
            "OwnerEmail",
            "owner_email",
            "Secret",
            "PreviousSecret",
            "Password",
            "PasswordHash",
            "Token",
            "Key",
            "ApiKey",
            "PlainTextKey",
        ],
        StringComparer.OrdinalIgnoreCase
    );

    private readonly IApiKeyInsightsRepository _repository;
    private readonly IApiKeyCounterStore _counterStore;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditLogRepository? _auditLogRepository;
    private readonly IUserReader? _userReader;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly TimeProvider _clock;

    public GetApiKeyInsightsQueryHandler(
        IApiKeyInsightsRepository repository,
        IApiKeyCounterStore counterStore,
        IIdEncryptionService idEncryption,
        IAuditLogRepository? auditLogRepository = null,
        IUserReader? userReader = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        TimeProvider? clock = null
    )
    {
        _repository = repository;
        _counterStore = counterStore;
        _idEncryption = idEncryption;
        _auditLogRepository = auditLogRepository;
        _userReader = userReader;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<Result<ApiKeyInsightsResponse>> Handle(
        GetApiKeyInsightsQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<ApiKeyInsightsResponse>(Error.NotFound("API key not found."));

        var keyId = decryptedKeyId.Value;
        var key = await _repository.GetKeyByIdAsync(request.TenantId, keyId, ct);
        if (key is null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyInsightsResponse>(Error.NotFound("API key not found."));

        var restrictedFields = await ApiKeyReadSecurityHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            ct
        );

        var days = Math.Clamp(request.Days, MinDays, MaxDays);
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var currentStart = today.AddDays(-(days - 1));
        var previousEnd = currentStart.AddDays(-1);
        var previousStart = previousEnd.AddDays(-(days - 1));

        var window = ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
        var singleKeyList = new[] { keyId };

        var dailyStats = await _repository.GetDailyStatsAsync(
            request.TenantId,
            singleKeyList,
            previousStart,
            today,
            ct
        );

        var todayStartUtc = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var liveToday = await _repository.GetUsageAggregatesByDayAsync(
            request.TenantId,
            singleKeyList,
            todayStartUtc,
            todayEndUtc,
            ct
        );

        var merged = new Dictionary<DateOnly, (long Total, long Success, long Errors, double AvgMs)>();
        foreach (var stat in dailyStats)
            merged[stat.Date] = (stat.TotalHits, stat.SuccessHits, stat.FailureHits, stat.AvgResponseTimeMs);

        foreach (var live in liveToday)
        {
            if (!merged.TryGetValue(live.Date, out var existing) || live.Total > existing.Total)
                merged[live.Date] = (live.Total, live.Success, live.Errors, live.AvgLatencyMs);
        }

        long totalRequests = 0;
        long totalSuccess = 0;
        long totalErrors = 0;
        double latencyWeighted = 0;
        long previousPeriodRequests = 0;

        var dailyVolume = new List<ApiKeyDailyTrendPoint>(days);
        foreach (var (date, row) in merged)
        {
            if (date >= previousStart && date <= previousEnd)
                previousPeriodRequests += row.Total;
        }

        for (var i = 0; i < days; i++)
        {
            var date = currentStart.AddDays(i);
            merged.TryGetValue(date, out var row);
            totalRequests += row.Total;
            totalSuccess += row.Success;
            totalErrors += row.Errors;
            latencyWeighted += row.AvgMs * row.Total;

            dailyVolume.Add(
                new ApiKeyDailyTrendPoint(
                    date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    row.Total,
                    row.Success,
                    row.Errors,
                    Math.Round(row.AvgMs, 2)
                )
            );
        }

        var deltaPct =
            previousPeriodRequests > 0
                ? Math.Round(
                    (double)(totalRequests - previousPeriodRequests)
                        / previousPeriodRequests
                        * 100.0,
                    1
                )
                : (double?)null;
        var successRatePct =
            totalRequests > 0 ? Math.Round((double)totalSuccess / totalRequests * 100.0, 1) : 0.0;
        var errorRatePct =
            totalRequests > 0 ? Math.Round((double)totalErrors / totalRequests * 100.0, 1) : 0.0;
        var avgLatencyMs =
            totalRequests > 0 ? Math.Round(latencyWeighted / totalRequests, 2) : 0.0;

        var periodStartUtc = currentStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var blockedHits = await _repository.GetBlockedUsageCountAsync(
            request.TenantId,
            keyId,
            periodStartUtc,
            todayEndUtc,
            ct
        );

        long currentMonthHits;
        try
        {
            currentMonthHits =
                await _counterStore.GetAsync(window.CacheKey(keyId), ct) is long cached && cached >= 0
                    ? cached
                    : await _repository.GetNonBlockedUsageCountAsync(
                        request.TenantId,
                        keyId,
                        window.CycleStartUtc,
                        window.CycleEndUtc,
                        ct
                    );
        }
        catch (ApiKeyCounterUnavailableException)
        {
            currentMonthHits = await _repository.GetNonBlockedUsageCountAsync(
                request.TenantId,
                keyId,
                window.CycleStartUtc,
                window.CycleEndUtc,
                ct
            );
        }

        var quotaUsedPercent =
            key.MonthlyQuota is > 0
                ? Math.Round((double)currentMonthHits / key.MonthlyQuota.Value * 100.0, 1)
                : 0.0;

        var hideIp =
            restrictedFields.Contains("ipAddress") || restrictedFields.Contains("lastUsedFromIp");
        var recentLogs = await _repository.GetRecentUsageLogsAsync(
            request.TenantId,
            keyId,
            MaxRecentActivity,
            ct
        );
        var recentActivity = recentLogs
            .Select(l => new ApiKeyActivityEntry(
                _idEncryption.Encrypt(l.Id),
                l.Endpoint,
                l.Method,
                l.StatusCode,
                l.ResponseTimeMs,
                hideIp ? null : l.IpAddress,
                l.RequestedAt
            ))
            .ToList();

        var timeline = await BuildAuditTimelineAsync(request.TenantId, keyId, ct);

        var owner = await ApiKeyReadSecurityHelper.ResolvePrincipalAsync(
            request.TenantId,
            key.OwnerUserId,
            _userReader,
            _idEncryption,
            restrictedFields,
            ct
        );
        var creator =
            key.CreatedBy.HasValue && key.CreatedBy == key.OwnerUserId
                ? owner
                : await ApiKeyReadSecurityHelper.ResolvePrincipalAsync(
                    request.TenantId,
                    key.CreatedBy,
                    _userReader,
                    _idEncryption,
                    restrictedFields,
                    ct
                );

        var posture = ApiKeySecurityPostureEvaluator.Evaluate(key, restrictedFields, now);

        return Result<ApiKeyInsightsResponse>.Success(
            new ApiKeyInsightsResponse(
                KeyId: _idEncryption.Encrypt(keyId),
                Days: days,
                TotalRequests: totalRequests,
                PreviousPeriodRequests: previousPeriodRequests,
                DeltaPct: deltaPct,
                SuccessRatePct: successRatePct,
                ErrorRatePct: errorRatePct,
                BlockedHits: blockedHits,
                AvgLatencyMs: avgLatencyMs,
                MonthlyQuota: key.MonthlyQuota,
                CurrentMonthHits: currentMonthHits,
                QuotaUsedPercent: quotaUsedPercent,
                QuotaResetDay: window.ResetDay,
                CycleStartUtc: window.CycleStartUtc,
                CycleEndUtc: window.CycleEndUtc,
                DailyVolume: dailyVolume,
                RecentActivity: recentActivity,
                AuditTimeline: timeline,
                Owner: owner,
                Creator: creator,
                SecurityPosture: posture
            )
        );
    }

    private async Task<IReadOnlyList<ApiKeyAuditTimelineEntry>> BuildAuditTimelineAsync(
        Guid tenantId,
        Guid keyId,
        CancellationToken ct
    )
    {
        var entries = new List<ApiKeyAuditTimelineEntry>();

        var scopeChanges = await _repository.GetScopeChangesAsync(
            tenantId,
            keyId,
            MaxAuditTimeline,
            ct
        );
        foreach (var sc in scopeChanges)
        {
            entries.Add(
                new ApiKeyAuditTimelineEntry(
                    EncryptedEventId: _idEncryption.Encrypt(sc.Id),
                    OccurredAtUtc: sc.ChangedAt,
                    Action: "ScopesUpdated",
                    ActorDisplayName: string.IsNullOrWhiteSpace(sc.ChangedByUserName)
                        ? "System"
                        : sc.ChangedByUserName,
                    Summary: "API key scopes updated.",
                    ChangedFieldNames: ["Scopes"]
                )
            );
        }

        if (_auditLogRepository is not null)
        {
            // Mandatory non-empty tenant + entity filters; zero raw OldValues/NewValues/UserAgent/UserId leakage.
            var auditPage = await _auditLogRepository.GetPagedAsync(
                new AuditLogFilter
                {
                    TenantIds = [tenantId],
                    EntityTypes = ["ApiKey"],
                    EntityIds = [keyId.ToString("D")],
                    SortBy = "timestamp",
                    SortDirection = "desc",
                },
                page: 1,
                pageSize: MaxAuditTimeline,
                ct: ct
            );

            foreach (var log in auditPage.Items)
            {
                var safeFields = ParseSafeChangedFields(log.ChangedProperties);
                entries.Add(
                    new ApiKeyAuditTimelineEntry(
                        EncryptedEventId: _idEncryption.Encrypt(log.Id),
                        OccurredAtUtc: log.Timestamp,
                        Action: log.EventType,
                        ActorDisplayName: string.IsNullOrWhiteSpace(log.Username)
                            ? "System"
                            : log.Username,
                        Summary: BuildSafeSummary(log.EventType, safeFields),
                        ChangedFieldNames: safeFields
                    )
                );
            }
        }

        return entries
            .OrderByDescending(e => e.OccurredAtUtc)
            .Take(MaxAuditTimeline)
            .ToList();
    }

    private static List<string> ParseSafeChangedFields(string? changedProperties)
    {
        if (string.IsNullOrWhiteSpace(changedProperties))
            return [];

        return changedProperties
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(name => !RedactedAuditPropertyNames.Contains(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string BuildSafeSummary(string eventType, IReadOnlyList<string> safeFields) =>
        safeFields.Count > 0
            ? $"{eventType}: {string.Join(", ", safeFields)}"
            : eventType;
}
