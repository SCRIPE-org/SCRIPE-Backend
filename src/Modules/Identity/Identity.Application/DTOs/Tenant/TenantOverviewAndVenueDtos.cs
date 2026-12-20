using System.Text.Json;
using System.Text.Json.Serialization;
using Identity.Domain.Enums;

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

/// <summary>
/// Response DTO for <c>GET/PUT /api/v1/tenant-settings/overview-layout</c>.
/// </summary>
public sealed record TenantOverviewLayoutDto(
    int Version,
    IReadOnlyList<TenantOverviewWidgetItemDto> Widgets,
    string? OverviewLayoutJson,
    byte[]? RowVersion = null
);

/// <summary>
/// Request payload for <c>PUT /api/v1/tenant-settings/overview-layout</c>.
/// Accepts either structured <see cref="Widgets"/> or a bounded <see cref="OverviewLayoutJson"/> string (not both).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateTenantOverviewLayoutRequest(
    int Version = 1,
    IReadOnlyList<TenantOverviewWidgetItemDto>? Widgets = null,
    string? OverviewLayoutJson = null,
    byte[]? RowVersion = null
);

/// <summary>
/// Response DTO for <c>GET/PUT /api/v1/tenant-settings/venue-scope-mode</c>.
/// </summary>
public sealed record TenantVenueScopeModeDto(
    VenueOperatorScopeMode VenueOperatorScopeMode,
    VenueOperatorScopeMode OperationalScopeMode,
    byte[]? RowVersion = null
);

/// <summary>
/// Request payload for <c>PUT /api/v1/tenant-settings/venue-scope-mode</c>.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateTenantVenueScopeModeRequest(
    VenueOperatorScopeMode? VenueOperatorScopeMode = null,
    VenueOperatorScopeMode? OperationalScopeMode = null,
    byte[]? RowVersion = null,
    string? StepUpToken = null
)
{
    /// <summary>Resolves the effective operational scope mode across neutral and legacy aliases.</summary>
    public VenueOperatorScopeMode? ResolveOperationalScopeMode() =>
        OperationalScopeMode ?? VenueOperatorScopeMode;
}
