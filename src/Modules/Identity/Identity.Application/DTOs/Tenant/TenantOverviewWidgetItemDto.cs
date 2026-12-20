using System.Text.Json;
using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Semantic widget layout item for the governed Tenant Command Center (<c>/overview</c>).
/// Arbitrary renderer blobs are disallowed per <c>WGT-DEC-02</c>.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantOverviewWidgetItemDto(
    string Id,
    string WidgetId,
    int ColSpan,
    bool Visible = true,
    string? CustomTitle = null,
    IReadOnlyDictionary<string, JsonElement>? Settings = null
);
