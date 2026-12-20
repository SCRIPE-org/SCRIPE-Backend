namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for <c>GET/PUT /api/v1/tenant-settings/overview-layout</c>.
/// </summary>
public sealed record TenantOverviewLayoutDto(
    int Version,
    IReadOnlyList<TenantOverviewWidgetItemDto> Widgets,
    string? OverviewLayoutJson,
    byte[]? RowVersion = null
);
