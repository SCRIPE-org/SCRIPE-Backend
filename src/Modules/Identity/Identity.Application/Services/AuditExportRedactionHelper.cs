using Core.Application.Abstractions;
using Core.Application.DTOs;

namespace Identity.Application.Services;

/// <summary>
/// Shared field-level security (FLS) redaction and tenant-scope intersection helpers
/// for audit and dashboard file export handlers across CSV, Excel, and PDF formats.
/// </summary>
public static class AuditExportRedactionHelper
{
    /// <summary>
    /// Resolves and unions restricted field keys across the specified RBAC permission resources.
    /// Returns an empty set when no resolver is supplied or the caller is the protected system admin.
    /// </summary>
    public static async Task<IReadOnlySet<string>> ResolveRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        ICurrentUser currentUser,
        CancellationToken ct,
        params string[] resources
    )
    {
        if (resolver is null || currentUser.IsSystemProtectedAdmin || resources.Length == 0)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var combined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resources)
        {
            if (string.IsNullOrWhiteSpace(resource))
                continue;

            var fields = await resolver.GetRestrictedFieldsAsync(resource, ct);
            foreach (var field in fields)
                combined.Add(field);
        }

        return combined;
    }

    /// <summary>
    /// Intersects two nullable data-scope tenant lists where <see langword="null"/> represents platform-wide access.
    /// </summary>
    public static IReadOnlyList<Guid>? IntersectTenantScopes(
        IReadOnlyList<Guid>? primary,
        IReadOnlyList<Guid>? secondary
    )
    {
        if (primary is null)
            return secondary;

        if (secondary is null)
            return primary;

        var allowed = secondary.ToHashSet();
        return primary.Where(allowed.Contains).Distinct().ToList();
    }

    /// <summary>
    /// Redacts restricted fields from <see cref="AuditExportData"/> rows, summary metadata,
    /// filter echoes, and top-user / top-IP aggregates prior to CSV, Excel, or PDF serialization.
    /// </summary>
    public static AuditExportData Scrub(AuditExportData data, IReadOnlySet<string> restricted)
    {
        if (restricted.Count == 0)
            return data;

        var hideUsername = restricted.Contains("username") || restricted.Contains("userName");
        var hideIp = restricted.Contains("ipAddress") || restricted.Contains("ip");
        var hideEndpoint = restricted.Contains("endpoint");
        var hideError = restricted.Contains("errorMessage");
        var hideEntityType = restricted.Contains("entityType");
        var hideEntityId = restricted.Contains("entityId");
        var hideHttpMethod = restricted.Contains("httpMethod");
        var hideEventType = restricted.Contains("eventType");
        var hideTenantId = restricted.Contains("tenantId");
        var hideFilterSearch =
            hideUsername
            || hideIp
            || hideEndpoint
            || hideError
            || hideEntityType
            || hideEntityId
            || hideEventType;

        if (
            !hideUsername
            && !hideIp
            && !hideEndpoint
            && !hideError
            && !hideEntityType
            && !hideEntityId
            && !hideHttpMethod
            && !hideEventType
            && !hideTenantId
        )
        {
            return data;
        }

        var scrubbedRows = data
            .Rows.Select(r =>
                r with
                {
                    EventType = hideEventType ? "[REDACTED]" : r.EventType,
                    HttpMethod = hideHttpMethod ? null : r.HttpMethod,
                    Endpoint = hideEndpoint ? null : r.Endpoint,
                    EntityType = hideEntityType ? null : r.EntityType,
                    EntityId = hideEntityId ? null : r.EntityId,
                    Username = hideUsername ? null : r.Username,
                    IpAddress = hideIp ? null : r.IpAddress,
                    ErrorMessage = hideError ? null : r.ErrorMessage,
                    TenantId = hideTenantId ? null : r.TenantId,
                }
            )
            .ToList();

        var scrubbedTopIPs = hideIp
            ? []
            : data
                .TopIPs.Select(ip => hideUsername ? ip with { LastUsername = null } : ip)
                .ToList();

        return new AuditExportData
        {
            FilterEventType = hideEventType ? null : data.FilterEventType,
            FilterUsername = hideUsername ? null : data.FilterUsername,
            FilterEntityType = hideEntityType ? null : data.FilterEntityType,
            FilterSearch = hideFilterSearch ? null : data.FilterSearch,
            FilterDateFrom = data.FilterDateFrom,
            FilterDateTo = data.FilterDateTo,
            FilterIsSuccess = data.FilterIsSuccess,
            GeneratedAt = data.GeneratedAt,
            GeneratedBy = hideUsername ? null : data.GeneratedBy,
            TenantName = data.TenantName,
            Rows = scrubbedRows,
            TotalEvents = data.TotalEvents,
            SuccessCount = data.SuccessCount,
            FailureCount = data.FailureCount,
            UniqueUsers = hideUsername ? 0 : data.UniqueUsers,
            UniqueIPs = hideIp ? 0 : data.UniqueIPs,
            TopEventType = hideEventType ? null : data.TopEventType,
            PeakHour = data.PeakHour,
            EventDistribution = hideEventType ? [] : data.EventDistribution,
            DailyActivity = data.DailyActivity,
            TopUsers = hideUsername ? [] : data.TopUsers,
            TopIPs = scrubbedTopIPs,
            SecurityEvents = hideEventType ? [] : data.SecurityEvents,
        };
    }
}
