using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Pure telemetry sanitization, percentile, and audit-redaction helpers for webhook dashboard queries.
/// </summary>
internal static class WebhookDashboardMetricsHelper
{
    private const int MaxTopEndpoints = 5;

    private static readonly HashSet<string> RedactedAuditPropertyNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "Secret",
        "SigningSecret",
        "PreviousSecret",
        "EncryptedSecret",
        "PreviousEncryptedSecret",
        "SecretHash",
        "Url",
        "RequestUrl",
        "RequestHeaders",
        "PayloadJson",
        "ResponseBody",
        "OwnerEmail",
        "Email",
    };

    internal static string BuildSafeOrigin(string? url)
    {
        if (
            string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || string.IsNullOrEmpty(uri.Host)
        )
        {
            return string.Empty;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != "https" && scheme != "http")
            return string.Empty;

        var host = uri.Host.ToLowerInvariant();
        return uri.IsDefaultPort ? $"{scheme}://{host}" : $"{scheme}://{host}:{uri.Port}";
    }

    internal static bool IsAutoDisabled(WebhookSubscription sub) =>
        string.Equals(sub.LastDeliveryStatus, "Auto-disabled", StringComparison.OrdinalIgnoreCase)
        || (sub.MaxConsecutiveFailures > 0 && sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures);

    internal static double ComputeP95LatencyMs(IReadOnlyList<WebhookDashboardLogRow> rows)
    {
        if (rows.Count == 0)
            return 0.0;

        var sorted = rows.Select(static r => r.LatencyMs).Order().ToArray();
        var index = Math.Clamp((int)Math.Ceiling(0.95 * sorted.Length) - 1, 0, sorted.Length - 1);
        return Math.Round(sorted[index], 1);
    }

    internal static string BuildInitials(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return "SY";

        var parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            return string.Concat(
                    char.ToUpperInvariant(parts[0][0]),
                    char.ToUpperInvariant(parts[1][0])
                );
        }

        var single = parts[0];
        return single.Length >= 2
            ? single[..2].ToUpperInvariant()
            : single.ToUpperInvariant();
    }

    internal static List<string> ParseSafeChangedFields(string? changedProperties)
    {
        if (string.IsNullOrWhiteSpace(changedProperties))
            return [];

        return changedProperties
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static name => !RedactedAuditPropertyNames.Contains(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static List<WebhookDailyTrendPoint> BuildDailyTrend(
        DateOnly periodStartDate,
        int days,
        IReadOnlyList<WebhookDashboardLogRow> currentLogs
    )
    {
        var logsByDay = currentLogs
            .GroupBy(static l => DateOnly.FromDateTime(l.CreatedAt))
            .ToDictionary(static g => g.Key, static g => g.ToList());

        var dailyTrend = new List<WebhookDailyTrendPoint>(days);
        for (var i = 0; i < days; i++)
        {
            var day = periodStartDate.AddDays(i);
            var dateStr = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (logsByDay.TryGetValue(day, out var dayRows) && dayRows.Count > 0)
            {
                var dayDelivered = dayRows.Count(static r => r.IsSuccess);
                var dayFailed = dayRows.Count(static r => IsFailureStatus(r.Status));
                dailyTrend.Add(
                    new WebhookDailyTrendPoint(
                        dateStr,
                        dayRows.Count,
                        dayDelivered,
                        dayFailed,
                        Math.Round(dayRows.Average(static r => r.LatencyMs), 1)
                    )
                );
            }
            else
            {
                dailyTrend.Add(new WebhookDailyTrendPoint(dateStr, 0, 0, 0, 0));
            }
        }

        return dailyTrend;
    }

    internal static (
        List<WebhookTopEndpointItem> TopEndpoints,
        List<WebhookEndpointUsageItem> PerEndpointUsage
    ) BuildEndpointBreakdowns(
        IReadOnlyList<WebhookSubscription> subs,
        IReadOnlyList<WebhookDashboardLogRow> currentLogs,
        long totalDeliveriesPeriod,
        IIdEncryptionService idEncryption
    )
    {
        var logsBySub = currentLogs
            .GroupBy(static l => l.SubscriptionId)
            .ToDictionary(static g => g.Key, static g => g.ToList());

        var perEndpointUsage = new List<WebhookEndpointUsageItem>(subs.Count);
        var topCandidates = new List<WebhookTopEndpointItem>(subs.Count);

        foreach (var sub in subs)
        {
            var encryptedId = idEncryption.Encrypt(sub.Id);
            var isAutoDisabled = !sub.IsActive && IsAutoDisabled(sub);

            long subTotal = 0;
            long subDelivered = 0;
            long subFailed = 0;
            if (logsBySub.TryGetValue(sub.Id, out var subRows))
            {
                subTotal = subRows.Count;
                subDelivered = subRows.Count(static r => r.IsSuccess);
                subFailed = subRows.Count(static r => IsFailureStatus(r.Status));
            }

            var subSuccessRate =
                subTotal > 0 ? Math.Round((double)subDelivered / subTotal * 100.0, 1) : 0.0;
            var sharePct =
                totalDeliveriesPeriod > 0
                    ? Math.Round((double)subTotal / totalDeliveriesPeriod * 100.0, 1)
                    : 0.0;

            perEndpointUsage.Add(
                new WebhookEndpointUsageItem(
                    encryptedId,
                    subTotal,
                    subSuccessRate,
                    subFailed,
                    sub.ConsecutiveFailures,
                    isAutoDisabled
                )
            );
            topCandidates.Add(
                new WebhookTopEndpointItem(
                    encryptedId,
                    sub.Name,
                    BuildSafeOrigin(sub.Url),
                    sub.Description,
                    sub.Environment.ToString(),
                    sub.UseCase,
                    sub.IconKey,
                    sub.IconColor,
                    subTotal,
                    subDelivered,
                    subFailed,
                    subSuccessRate,
                    sharePct,
                    isAutoDisabled
                )
            );
        }

        var topEndpoints = topCandidates
            .OrderByDescending(static e => e.DeliveriesInPeriod)
            .ThenBy(static e => e.Name ?? e.UrlHost, StringComparer.OrdinalIgnoreCase)
            .Take(MaxTopEndpoints)
            .ToList();

        return (topEndpoints, perEndpointUsage);
    }

    internal static bool IsFailureStatus(DeliveryStatus status) =>
        status is DeliveryStatus.Retrying or DeliveryStatus.DeadLettered or DeliveryStatus.Failed;
}
