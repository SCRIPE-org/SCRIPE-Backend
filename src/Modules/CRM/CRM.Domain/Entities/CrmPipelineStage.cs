using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Pipeline stage definition.
/// Each active pipeline maintains contiguous 1..5 sort-ordered stages.
/// Zero retirement fields are used; stages are active and ordered.
/// </summary>
public class CrmPipelineStage : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Identifier of parent pipeline.
    /// </summary>
    public Guid PipelineId { get; set; }

    /// <summary>
    /// EF Core navigation reference to parent pipeline.
    /// </summary>
    public virtual CrmPipeline Pipeline { get; set; } = null!;

    /// <summary>
    /// Unique stage key within the pipeline (e.g. "discovery", "qualification", "proposal", "negotiation", "decision").
    /// </summary>
    public string StageKey { get; set; } = null!;

    /// <summary>
    /// Contiguous sort order (strictly 1..5 permutation).
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// English display name of stage.
    /// </summary>
    public string LabelEn { get; set; } = null!;

    /// <summary>
    /// Optional Arabic display name of stage.
    /// </summary>
    public string? LabelAr { get; set; }

    private int? _probabilityPercent;

    /// <summary>
    /// Estimated win probability percentage (0-100) associated with this stage.
    /// </summary>
    public int? ProbabilityPercent
    {
        get => _probabilityPercent;
        set
        {
            if (value.HasValue && (value.Value < 0 || value.Value > 100))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Probability percent must be between 0 and 100."
                );
            }
            _probabilityPercent = value;
        }
    }

    /// <summary>
    /// JSON array of field names that must be populated before exiting this stage.
    /// </summary>
    public string? RequiredExitFieldsJson { get; set; }

    /// <summary>
    /// Concurrency token for stage edits.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances stage concurrency token.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Canonical status category ("todo" | "in_progress" | "done" | "lost").
    /// </summary>
    public string StatusCategory { get; set; } = "in_progress";

    /// <summary>
    /// Optional rotting / stagnation SLA target in days before escalation.
    /// </summary>
    public int? SlaTargetDays { get; set; }

    /// <summary>
    /// 2D Studio canvas X coordinate.
    /// </summary>
    public int? CanvasX { get; set; }

    /// <summary>
    /// 2D Studio canvas Y coordinate.
    /// </summary>
    public int? CanvasY { get; set; }

    /// <summary>
    /// Optional JSON dictionary of key-value metadata properties attached to the stage.
    /// </summary>
    public string? PropertiesJson { get; set; }

    /// <summary>
    /// Optional replacement stage ID when a status is safely retired/replaced.
    /// </summary>
    public Guid? MigratedToStageId { get; set; }

    /// <summary>
    /// Whether entering this stage automatically triggers Lead-to-Deal conversion (configurable per stage).
    /// </summary>
    public bool TriggerDealConversion { get; set; }

    /// <summary>
    /// Determines whether this stage represents a terminal outcome ("done" or "lost").
    /// </summary>
    public bool IsTerminalOutcome() =>
        string.Equals(StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
        || string.Equals(StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
        || IsLegacyTerminalStageKey(StageKey);

    /// <summary>
    /// Evaluates whether a raw stage key corresponds to a canonical terminal outcome key.
    /// </summary>
    public static bool IsLegacyTerminalStageKey(string? stageKey) =>
        !string.IsNullOrWhiteSpace(stageKey)
        && (
            stageKey.EndsWith(".closed_won", StringComparison.OrdinalIgnoreCase)
            || stageKey.EndsWith(".closed_lost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(stageKey, "terminal-won", StringComparison.OrdinalIgnoreCase)
            || string.Equals(stageKey, "terminal-lost", StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>
    /// Evaluates server-authoritative rule: Verified Contact is required
    /// when entering Proposal stage (or configured contact-gated stage) or any stage ordered at or after it,
    /// except for lost/disqualified stages.
    /// </summary>
    public bool RequiresVerifiedContact(int? proposalStageSortOrder = null)
    {
        if (
            string.Equals(StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
            || ProbabilityPercent == 0
        )
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(RequiredExitFieldsJson)
            && RequiredExitFieldsJson.Contains("canonicalContactId", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        if (
            !string.IsNullOrWhiteSpace(PropertiesJson)
            && (
                PropertiesJson.Contains(
                    "\"requiresVerifiedContact\":\"true\"",
                    StringComparison.OrdinalIgnoreCase
                )
                || PropertiesJson.Contains(
                    "\"requiresVerifiedContact\":true",
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
        {
            return true;
        }

        if (
            !string.IsNullOrWhiteSpace(StageKey)
            && (
                StageKey.EndsWith(".proposal", StringComparison.OrdinalIgnoreCase)
                || string.Equals(StageKey, "proposal", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return true;
        }

        if (proposalStageSortOrder.HasValue)
        {
            return SortOrder >= proposalStageSortOrder.Value;
        }

        return false;
    }
}
