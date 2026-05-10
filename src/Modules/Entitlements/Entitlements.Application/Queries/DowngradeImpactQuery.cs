using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

// ═══════════════════════════════════════════════════════════════
// DTOs
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Impact report showing which resources would overflow if the tenant
/// downgrades to the target edition.
/// </summary>
public sealed record DowngradeImpactReport(bool HasOverflow, List<ResourceOverflow> Overflows);

/// <summary>
/// Describes a single resource type that would overflow after downgrade.
/// </summary>
public sealed record ResourceOverflow(
    /// <summary>Entity name key for localization (e.g. "admin", "role")</summary>
    string ResourceType,
    /// <summary>Feature name that defines the limit (e.g. "Identity.Admins.MaxPerTenant")</summary>
    string FeatureName,
    /// <summary>Current count of this resource for the tenant</summary>
    int CurrentCount,
    /// <summary>Limit defined by the target edition (-1 = unlimited)</summary>
    int NewLimit,
    /// <summary>Number of excess items (CurrentCount - NewLimit), only when > 0</summary>
    int OverflowCount
);

// ═══════════════════════════════════════════════════════════════
// QUERY
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Query to retrieve a downgrade impact report before changing editions.
/// Returns which resources would overflow if the tenant switches to the target edition.
/// </summary>
public sealed record GetDowngradeImpactQuery(string TenantId, string TargetEditionId)
    : IQuery<DowngradeImpactReport>;

// ═══════════════════════════════════════════════════════════════
// HANDLER
// ═══════════════════════════════════════════════════════════════

/// <summary>Handler for GetDowngradeImpactQuery.</summary>
public sealed class GetDowngradeImpactQueryHandler
    : IQueryHandler<GetDowngradeImpactQuery, DowngradeImpactReport>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDowngradeImpactValidator _validator;

    public GetDowngradeImpactQueryHandler(
        IIdEncryptionService idEncryption,
        IDowngradeImpactValidator validator
    )
    {
        _idEncryption = idEncryption;
        _validator = validator;
    }

    public async Task<Result<DowngradeImpactReport>> Handle(
        GetDowngradeImpactQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var editionId = _idEncryption.Decrypt(request.TargetEditionId);

        if (tenantId == Guid.Empty || editionId == Guid.Empty)
            return Error.NotFound("ENTITY_INVALID_ID", "Invalid tenant or edition ID.");

        var report = await _validator.ValidateAsync(tenantId, editionId, ct);
        return report;
    }
}
