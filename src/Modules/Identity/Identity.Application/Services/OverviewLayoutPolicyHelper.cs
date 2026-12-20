using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Services;

/// <summary>
/// Strict semantic widget-ID allowlist, bounds, sanitization, and serialization helpers
/// for <c>TenantSettings.OverviewLayoutJson</c> (<c>CUST-063</c> / <c>WGT-DEC-02</c>).
/// Matches <c>TENANT_WIDGET_REGISTRY</c> in <c>SCRIPE-Frontend</c>.
/// </summary>
public static partial class OverviewLayoutPolicyHelper
{
    /// <summary>Supported overview layout schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Maximum serialized UTF-8 byte length for <c>OverviewLayoutJson</c>.</summary>
    public const int MaxUtf8Bytes = 10_000;

    /// <summary>Maximum custom widget title length.</summary>
    public const int MaxCustomTitleLength = 100;

    private sealed record WidgetSpec(int MinColSpan, int MaxColSpan, bool SupportsChartType);

    private static readonly HashSet<int> ValidColSpans = [3, 4, 6, 8, 12];

    private static readonly HashSet<string> AllowedChartTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "area",
        "bar",
        "line",
    };

    private static readonly Dictionary<string, WidgetSpec> AllowedWidgets = new(
        StringComparer.Ordinal
    )
    {
        ["heroBanner"] = new(4, 12, false),
        ["kpiCards"] = new(4, 12, false),
        ["getStarted"] = new(4, 12, false),
        ["needsAttention"] = new(3, 12, false),
        ["products"] = new(4, 12, false),
        ["quickActions"] = new(3, 12, false),
        ["usageGrid"] = new(4, 12, false),
        ["recentActivity"] = new(3, 12, false),
        ["activityCharts"] = new(4, 12, true),
        ["systemNotices"] = new(3, 12, false),
        ["successPartner"] = new(3, 12, false),
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 8,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [GeneratedRegex("^[a-zA-Z0-9_-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex InstanceIdPattern();

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record PersistedOverviewLayout(
        int Version,
        List<TenantOverviewWidgetItemDto>? Widgets
    );

    /// <summary>
    /// Validates and canonically serializes an overview layout update payload.
    /// Rejects unknown widget IDs, duplicate singletons, invalid column spans, unsafe titles,
    /// arbitrary renderer settings blobs, and payloads exceeding <see cref="MaxUtf8Bytes"/>.
    /// </summary>
    public static Result<(
        int Version,
        IReadOnlyList<TenantOverviewWidgetItemDto> Widgets,
        string CanonicalJson
    )> ValidateAndCanonicalize(UpdateTenantOverviewLayoutRequest request)
    {
        var hasWidgets = request.Widgets is not null;
        var hasJson = !string.IsNullOrWhiteSpace(request.OverviewLayoutJson);

        if (hasWidgets == hasJson)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Provide exactly one of 'widgets' or 'overviewLayoutJson'."
            );
        }

        var extracted = hasJson
            ? ParseUpdateJson(request.OverviewLayoutJson!)
            : Result.Success((request.Version, request.Widgets!));
        if (extracted.IsFailure)
            return extracted.Error;

        var (version, widgets) = extracted.Value;
        if (version != CurrentSchemaVersion)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Unsupported overview layout version. Expected {CurrentSchemaVersion}."
            );
        }

        if (widgets.Count > AllowedWidgets.Count)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Overview layout cannot exceed {AllowedWidgets.Count} widgets."
            );
        }

        var seenInstanceIds = new HashSet<string>(StringComparer.Ordinal);
        var seenWidgetIds = new HashSet<string>(StringComparer.Ordinal);
        var normalized = new List<TenantOverviewWidgetItemDto>(widgets.Count);

        foreach (var item in widgets)
        {
            var validatedItem = ValidateAndNormalizeWidget(item, seenInstanceIds, seenWidgetIds);
            if (validatedItem.IsFailure)
                return validatedItem.Error;

            normalized.Add(validatedItem.Value);
        }

        var canonicalJson = JsonSerializer.Serialize(
            new PersistedOverviewLayout(CurrentSchemaVersion, normalized),
            JsonOptions
        );
        if (Encoding.UTF8.GetByteCount(canonicalJson) > MaxUtf8Bytes)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Overview layout exceeds the maximum {MaxUtf8Bytes}-byte storage limit."
            );
        }

        return (CurrentSchemaVersion, normalized, canonicalJson);
    }

    /// <summary>
    /// Safely parses and validates persisted <c>OverviewLayoutJson</c> for zero-write GET responses,
    /// returning sanitized canonical JSON (<c>null</c> when unconfigured, empty, or invalid).
    /// </summary>
    public static (
        int Version,
        IReadOnlyList<TenantOverviewWidgetItemDto> Widgets,
        string? CanonicalJson
    ) ParseForRead(string? existingJson)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return (CurrentSchemaVersion, Array.Empty<TenantOverviewWidgetItemDto>(), null);

        try
        {
            var parsed = JsonSerializer.Deserialize<PersistedOverviewLayout>(
                existingJson,
                JsonOptions
            );
            if (parsed?.Widgets is null || parsed.Version != CurrentSchemaVersion)
                return (CurrentSchemaVersion, Array.Empty<TenantOverviewWidgetItemDto>(), null);

            var acceptedInstanceIds = new HashSet<string>(StringComparer.Ordinal);
            var acceptedWidgetIds = new HashSet<string>(StringComparer.Ordinal);
            var safe = new List<TenantOverviewWidgetItemDto>();

            foreach (var item in parsed.Widgets)
            {
                if (item is null)
                    continue;

                var candidateInstances = new HashSet<string>(
                    acceptedInstanceIds,
                    StringComparer.Ordinal
                );
                var candidateWidgets = new HashSet<string>(
                    acceptedWidgetIds,
                    StringComparer.Ordinal
                );
                var validated = ValidateAndNormalizeWidget(
                    item,
                    candidateInstances,
                    candidateWidgets
                );
                if (validated.IsFailure)
                    continue;

                acceptedInstanceIds.Add(validated.Value.Id);
                acceptedWidgetIds.Add(validated.Value.WidgetId);
                safe.Add(validated.Value);
            }

            if (safe.Count == 0)
                return (CurrentSchemaVersion, Array.Empty<TenantOverviewWidgetItemDto>(), null);

            var canonicalJson = JsonSerializer.Serialize(
                new PersistedOverviewLayout(CurrentSchemaVersion, safe),
                JsonOptions
            );
            return (CurrentSchemaVersion, safe, canonicalJson);
        }
        catch (JsonException)
        {
            return (CurrentSchemaVersion, Array.Empty<TenantOverviewWidgetItemDto>(), null);
        }
    }
}
