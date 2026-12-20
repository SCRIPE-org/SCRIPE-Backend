using Identity.Domain.Enums;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for <c>GET/PUT /api/v1/tenant-settings/venue-scope-mode</c>.
/// </summary>
public sealed record TenantVenueScopeModeDto(
    VenueOperatorScopeMode VenueOperatorScopeMode,
    VenueOperatorScopeMode OperationalScopeMode,
    byte[]? RowVersion = null
);
