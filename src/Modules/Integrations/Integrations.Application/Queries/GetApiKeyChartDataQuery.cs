using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the GetApiKeyChartDataQueryHandler type.
/// </summary>
public sealed class GetApiKeyChartDataQueryHandler
    : IRequestHandler<GetApiKeyChartDataQuery, Result<IReadOnlyList<ApiKeyChartDataPoint>>>
{
    private readonly IRepository<ApiKey, Guid> _keyRepo;
    private readonly IRepository<ApiKeyUsageLog, Guid> _logRepo;
    private readonly IRepository<ApiKeyDailyStats, Guid> _statsRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeyChartDataQueryHandler(
        IRepository<ApiKey, Guid> keyRepo,
        IRepository<ApiKeyUsageLog, Guid> logRepo,
        IRepository<ApiKeyDailyStats, Guid> statsRepo,
        IIdEncryptionService idEncryption
    )
    {
        _keyRepo = keyRepo;
        _logRepo = logRepo;
        _statsRepo = statsRepo;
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
            var logs = await _logRepo
                .AsQueryable()
                .Where(l =>
                    l.ApiKeyId == keyId
                    && l.RequestedAt >= request.StartDate
                    && l.RequestedAt <= request.EndDate
                )
                .AsNoTracking()
                .ToListAsync(ct);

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
            // Read from ApiKeyDailyStats
            var startDate = DateOnly.FromDateTime(request.StartDate);
            var endDate = DateOnly.FromDateTime(request.EndDate);

            var stats = await _statsRepo
                .AsQueryable()
                .Where(s => s.ApiKeyId == keyId && s.Date >= startDate && s.Date <= endDate)
                .AsNoTracking()
                .OrderBy(s => s.Date)
                .ToListAsync(ct);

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
