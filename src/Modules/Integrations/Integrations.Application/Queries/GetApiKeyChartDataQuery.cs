using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the ChartGranularity type.
/// </summary>
public enum ChartGranularity
{
    Hourly = 0,
    Daily = 1,
}

/// <summary>
/// Represents the GetApiKeyChartDataQuery type.
/// </summary>
public record GetApiKeyChartDataQuery(
    string KeyId,
    Guid TenantId,
    ChartGranularity Granularity,
    DateTime StartDate,
    DateTime EndDate,
    string? EndpointFilter = null,
    string? StatusCodeGroup = null // "2xx", "3xx", "4xx", "5xx"
) : IQuery<Result<IReadOnlyList<ApiKeyChartDataPoint>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the GetApiKeyChartDataQueryHandler type.
/// </summary>
public sealed class GetApiKeyChartDataQueryHandler
    : IRequestHandler<GetApiKeyChartDataQuery, Result<IReadOnlyList<ApiKeyChartDataPoint>>>
{
    private readonly IRepository<ApiKey, Guid> _keyRepo;
    private readonly IApiKeyReadRepository _readRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeyChartDataQueryHandler(
        IRepository<ApiKey, Guid> keyRepo,
        IApiKeyReadRepository readRepo,
        IIdEncryptionService idEncryption
    )
    {
        _keyRepo = keyRepo;
        _readRepo = readRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<ApiKeyChartDataPoint>>> Handle(
        GetApiKeyChartDataQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<IReadOnlyList<ApiKeyChartDataPoint>>(
                Error.NotFound("API key not found.")
            );
        var keyId = decryptedKeyId.Value;

        var key = await _keyRepo.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<IReadOnlyList<ApiKeyChartDataPoint>>(
                Error.NotFound("API key not found.")
            );

        if (request.Granularity == ChartGranularity.Hourly)
        {
            // Read from ApiKeyUsageLogs and group by hour
            var logs = await _readRepo.GetUsageLogsInRangeAsync(
                keyId,
                request.StartDate,
                request.EndDate,
                ct
            );

            var filtered = FilterLogs(logs, request.EndpointFilter, request.StatusCodeGroup);

            var points = filtered
                .GroupBy(l => new DateTime(
                    l.RequestedAt.Year,
                    l.RequestedAt.Month,
                    l.RequestedAt.Day,
                    l.RequestedAt.Hour,
                    0,
                    0,
                    DateTimeKind.Utc
                ))
                .OrderBy(g => g.Key)
                .Select(g => new ApiKeyChartDataPoint(
                    g.Key,
                    g.LongCount(),
                    g.LongCount(l => l.StatusCode >= 200 && l.StatusCode < 300),
                    g.LongCount(l => l.StatusCode >= 400),
                    g.Any() ? g.Average(l => l.ResponseTimeMs) : 0
                ))
                .ToList();

            return Result.Success<IReadOnlyList<ApiKeyChartDataPoint>>(points);
        }
        else
        {
            // ApiKeyDailyStats lacks endpoint and status-code breakdowns. When either filter is
            // supplied, aggregate filtered usage logs by UTC day instead of silently ignoring it.
            if (
                !string.IsNullOrWhiteSpace(request.EndpointFilter)
                || !string.IsNullOrWhiteSpace(request.StatusCodeGroup)
            )
            {
                var logs = await _readRepo.GetUsageLogsInRangeAsync(
                    keyId,
                    request.StartDate,
                    request.EndDate,
                    ct
                );
                var filtered = FilterLogs(logs, request.EndpointFilter, request.StatusCodeGroup);

                var filteredPoints = filtered
                    .GroupBy(l =>
                        DateOnly.FromDateTime(l.RequestedAt)
                            .ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                    )
                    .OrderBy(g => g.Key)
                    .Select(g => new ApiKeyChartDataPoint(
                        g.Key,
                        g.LongCount(),
                        g.LongCount(l => l.StatusCode >= 200 && l.StatusCode < 300),
                        g.LongCount(l => l.StatusCode >= 400),
                        g.Any() ? g.Average(l => l.ResponseTimeMs) : 0
                    ))
                    .ToList();

                return Result.Success<IReadOnlyList<ApiKeyChartDataPoint>>(filteredPoints);
            }

            // Read from ApiKeyDailyStats
            var startDate = DateOnly.FromDateTime(request.StartDate);
            var endDate = DateOnly.FromDateTime(request.EndDate);

            var stats = await _readRepo.GetDailyStatsInRangeAsync(keyId, startDate, endDate, ct);

            var points = stats
                .Select(s => new ApiKeyChartDataPoint(
                    s.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    s.TotalHits,
                    s.SuccessHits,
                    s.FailureHits,
                    s.AvgResponseTimeMs
                ))
                .ToList();

            return Result.Success<IReadOnlyList<ApiKeyChartDataPoint>>(points);
        }
    }

    private static IEnumerable<ApiKeyUsageLog> FilterLogs(
        IEnumerable<ApiKeyUsageLog> logs,
        string? endpoint,
        string? statusGroup
    )
    {
        if (!string.IsNullOrWhiteSpace(endpoint))
            logs = logs.Where(l =>
                l.Endpoint.Contains(endpoint, StringComparison.OrdinalIgnoreCase)
            );

        if (!string.IsNullOrWhiteSpace(statusGroup))
        {
            logs = statusGroup switch
            {
                "2xx" => logs.Where(l => l.StatusCode >= 200 && l.StatusCode < 300),
                "3xx" => logs.Where(l => l.StatusCode >= 300 && l.StatusCode < 400),
                "4xx" => logs.Where(l => l.StatusCode >= 400 && l.StatusCode < 500),
                "5xx" => logs.Where(l => l.StatusCode >= 500),
                _ => logs,
            };
        }

        return logs;
    }
}
