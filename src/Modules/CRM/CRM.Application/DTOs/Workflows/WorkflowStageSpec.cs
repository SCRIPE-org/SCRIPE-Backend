namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Domain-agnostic workflow stage / status specification (2..N stages).
/// </summary>
public sealed record WorkflowStageSpec(
    string StageKey,
    int SortOrder,
    string StatusCategory,
    string LabelEn,
    string? LabelAr = null,
    int ProbabilityPercent = 50,
    int SlaTargetDays = 0,
    bool TriggersDealConversion = false,
    IReadOnlyList<string>? RequiredExitFields = null,
    IReadOnlyDictionary<string, string>? Properties = null,
    bool AllowInboundFromAny = false
)
{
    /// <summary>
    /// Indicates whether any stage in the workflow can transition directly to this stage via a synthesized or wildcard inbound transition.
    /// </summary>
    public bool IsInboundAllowedFromAny =>
        AllowInboundFromAny
        || (
            Properties != null
            && Properties.TryGetValue("allowInboundFromAny", out var v)
            && (string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1")
        );
}

