namespace CRM.Application.Authorization;

/// <summary>
/// Resolved active visibility grants and mandatory restricted-resource boundaries for an ambient
/// caller and tenant under Option D (D4/B-v2 Bound Grants + Section 2B Restricted Pipeline Gate).
/// </summary>
public sealed record CrmActiveGrants(
    IReadOnlySet<Guid> GrantedTeamIds,
    IReadOnlySet<Guid> GrantedOwnerUserIds,
    IReadOnlySet<Guid> GrantedRecordIds,
    bool HasTenantAll = false,
    bool CanViewUnassigned = false,
    IReadOnlySet<Guid>? RestrictedPipelineIds = null,
    IReadOnlySet<Guid>? AccessiblePipelineIds = null,
    IReadOnlySet<Guid>? ManagedPipelineIds = null,
    bool HasRestrictedPipelineOverride = false,
    string EffectiveScope = "own",
    string? ProvenanceLabel = null
)
{
    public static readonly CrmActiveGrants Empty = new(
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        new HashSet<Guid>()
    );
}
