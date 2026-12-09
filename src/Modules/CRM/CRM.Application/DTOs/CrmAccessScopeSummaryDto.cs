namespace CRM.Application.DTOs;

/// <summary>
/// Server-authoritative summary of the caller's effective CRM record access scope ceiling
/// (Option D Bound Grant evaluator output powering <c>&lt;AccessScopeBadge /&gt;</c> and adaptive filters).
/// </summary>
public sealed record CrmAccessScopeSummaryDto(
    string EffectiveScope,
    string? ProvenanceLabel,
    bool HasRestrictedPipelines,
    bool CanFilterByOwner,
    bool CanFilterByTeam,
    bool CanViewUnassigned,
    IReadOnlyDictionary<string, string>? EntityScopes = null
);
