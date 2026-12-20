using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Tenant;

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
