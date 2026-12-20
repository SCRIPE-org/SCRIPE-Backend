using System.Text.Json.Serialization;
using Identity.Domain.Enums;

namespace Identity.Application.DTOs.Tenant;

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
