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
    public Guid? TenantId { get; set; }

    public Guid PipelineId { get; set; }
    public virtual CrmPipeline Pipeline { get; set; } = null!;

    public string StageKey { get; set; } = null!;
    public int SortOrder { get; set; }
    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    private int? _probabilityPercent;
    public int? ProbabilityPercent
    {
        get => _probabilityPercent;
        set
        {
            if (value.HasValue && (value.Value < 0 || value.Value > 100))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Probability percent must be between 0 and 100.");
            }
            _probabilityPercent = value;
        }
    }

    public string? RequiredExitFieldsJson { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Evaluates server-authoritative rule: Verified Party is strictly required
    /// when entering Proposal stage or any stage ordered at or after Proposal.
    /// </summary>
    public bool RequiresVerifiedParty(int proposalStageSortOrder) => SortOrder >= proposalStageSortOrder;
}
