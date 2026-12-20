using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Updates the governed Tenant Command Center (<c>/overview</c>) widget layout on <c>TenantSettings</c>.
/// Enforces <c>tenant_settings.update</c>, <c>!IsImpersonating</c>, <c>RowVersion</c> concurrency,
/// semantic widget-ID allowlist validation (<c>WGT-DEC-02</c>), and durable audit logging.
/// </summary>
public sealed record UpdateCurrentTenantOverviewLayoutCommand(
    UpdateTenantOverviewLayoutRequest Payload,
    byte[]? RowVersion = null
) : ICommand<TenantOverviewLayoutDto>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";

    /// <summary>Idempotency key for deduplicating duplicate mutations.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Cache prefixes invalidated when tenant overview layout changes.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantSettings:"];
}
