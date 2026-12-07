using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Application.RowLevelSecurity;

/// <summary>
/// Immutable snapshot of the ambient multi-tenant Row-Level Security session context
/// stamped onto relational database transactions and connections.
/// </summary>
/// <param name="EffectiveTenantId">The active tenant identifier for tenant-scoped execution, or <c>null</c> when operating outside a tenant.</param>
/// <param name="HomeTenantId">The authenticated actor's immutable home tenant identifier from JWT claims, if any.</param>
/// <param name="AllowedTenantIds">Optional sorted set of additional tenant identifiers permitted for hierarchy reads.</param>
/// <param name="IsPlatformScope">True only for authenticated platform administrators operating in platform scope without tenant drill-down.</param>
/// <param name="ElevationReason">Active audited elevation reason, or <see cref="RlsElevationReason.None"/> under standard isolation.</param>
public sealed record RlsSessionContextSnapshot(
    Guid? EffectiveTenantId,
    Guid? HomeTenantId,
    IReadOnlyList<Guid> AllowedTenantIds,
    bool IsPlatformScope,
    RlsElevationReason ElevationReason
)
{
    /// <summary>
    /// Gets the fail-closed empty snapshot representing an unauthenticated, non-elevated context.
    /// </summary>
    public static RlsSessionContextSnapshot Empty { get; } =
        new(null, null, Array.Empty<Guid>(), false, RlsElevationReason.None);

    /// <summary>
    /// Gets a value indicating whether an explicit RLS elevation bypass is active for this snapshot.
    /// <see cref="RlsElevationReason.HierarchyRead"/> is strictly read-only and never activates full
    /// database RLS bypass; hierarchical reads are scoped exclusively via <see cref="AllowedTenantIds"/>.
    /// </summary>
    public bool IsBypassActive =>
        ElevationReason != RlsElevationReason.None
        && ElevationReason != RlsElevationReason.HierarchyRead;

    /// <summary>
    /// Computes a deterministic canonical fingerprint representing all security-relevant fields
    /// in this snapshot, enabling O(1) change detection per transaction or connection.
    /// </summary>
    /// <returns>A canonical string fingerprint.</returns>
    public string ComputeFingerprint()
    {
        var sb = new StringBuilder(128);
        sb.Append(EffectiveTenantId?.ToString("N") ?? string.Empty);
        sb.Append('|');
        sb.Append(HomeTenantId?.ToString("N") ?? string.Empty);
        sb.Append('|');

        if (AllowedTenantIds is { Count: > 0 })
        {
            var normalized = AllowedTenantIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .OrderBy(id => id);

            var first = true;
            foreach (var tenantId in normalized)
            {
                if (!first)
                    sb.Append(',');
                sb.Append(tenantId.ToString("N"));
                first = false;
            }
        }

        sb.Append('|');
        sb.Append(IsPlatformScope ? '1' : '0');
        sb.Append('|');
        sb.Append((int)ElevationReason);
        return sb.ToString();
    }
}
