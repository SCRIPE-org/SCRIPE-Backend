using System.Text;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Validation;

namespace Identity.Application.Services;

/// <summary>
/// JSON parsing and schema validation helpers for governed tenant overview layouts.
/// </summary>
public static partial class OverviewLayoutPolicyHelper
{
    private static Result<(
        int Version,
        IReadOnlyList<TenantOverviewWidgetItemDto> Widgets
    )> ParseUpdateJson(string rawJson)
    {
        if (Encoding.UTF8.GetByteCount(rawJson) > MaxUtf8Bytes)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Overview layout exceeds the maximum {MaxUtf8Bytes}-byte storage limit."
            );
        }

        PersistedOverviewLayout? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<PersistedOverviewLayout>(rawJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Overview layout JSON is malformed or contains unsupported properties."
            );
        }

        if (parsed?.Widgets is null)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Overview layout JSON must include a 'widgets' array."
            );
        }

        return (parsed.Version, parsed.Widgets);
    }

    private static Result<TenantOverviewWidgetItemDto> ValidateAndNormalizeWidget(
        TenantOverviewWidgetItemDto? item,
        HashSet<string> seenInstanceIds,
        HashSet<string> seenWidgetIds
    )
    {
        if (item is null)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Overview layout widgets cannot contain null entries."
            );
        }

        var instanceId = item.Id?.Trim() ?? string.Empty;
        if (!InstanceIdPattern().IsMatch(instanceId) || !seenInstanceIds.Add(instanceId))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Each widget must have a unique alphanumeric instance id (1-64 chars)."
            );
        }

        var widgetId = item.WidgetId?.Trim() ?? string.Empty;
        if (!AllowedWidgets.TryGetValue(widgetId, out var spec))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Widget '{widgetId}' is not in the approved Tenant Command Center registry."
            );
        }

        if (!seenWidgetIds.Add(widgetId))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Duplicate singleton widget '{widgetId}' is not allowed."
            );
        }

        if (
            !ValidColSpans.Contains(item.ColSpan)
            || item.ColSpan < spec.MinColSpan
            || item.ColSpan > spec.MaxColSpan
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Widget '{widgetId}' colSpan must be in {{3,4,6,8,12}} within [{spec.MinColSpan},{spec.MaxColSpan}]."
            );
        }

        string? sanitizedTitle = null;
        if (item.CustomTitle is not null)
        {
            var trimmedTitle = item.CustomTitle.Trim();
            if (trimmedTitle.Length > MaxCustomTitleLength)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Widget custom title cannot exceed {MaxCustomTitleLength} characters."
                );
            }

            if (
                trimmedTitle.Length > 0
                && BrandingJsonSanitizer.ContainsDangerousDisplayText(trimmedTitle, out _)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Widget '{widgetId}' custom title contains disallowed content."
                );
            }

            sanitizedTitle = trimmedTitle.Length == 0 ? null : trimmedTitle;
        }

        var settingsResult = ValidateWidgetSettings(widgetId, spec, item.Settings);
        if (settingsResult.IsFailure)
            return settingsResult.Error;

        return new TenantOverviewWidgetItemDto(
            instanceId,
            widgetId,
            item.ColSpan,
            item.Visible,
            sanitizedTitle,
            settingsResult.Value
        );
    }

    private static Result<Dictionary<string, JsonElement>?> ValidateWidgetSettings(
        string widgetId,
        WidgetSpec spec,
        IReadOnlyDictionary<string, JsonElement>? settings
    )
    {
        if (settings is not { Count: > 0 })
            return (Dictionary<string, JsonElement>?)null;

        if (!spec.SupportsChartType || settings.Count > 1)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Widget '{widgetId}' does not permit arbitrary settings overrides."
            );
        }

        if (
            !settings.TryGetValue("chartType", out var chartTypeEl)
            || chartTypeEl.ValueKind != JsonValueKind.String
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Widget '{widgetId}' only allows string setting 'chartType'."
            );
        }

        var chartType = chartTypeEl.GetString()?.Trim().ToLowerInvariant();
        if (chartType is null || !AllowedChartTypes.Contains(chartType))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid chartType. Allowed values: area, bar, line."
            );
        }

        return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            ["chartType"] = JsonSerializer.SerializeToElement(chartType, JsonOptions),
        };
    }
}
