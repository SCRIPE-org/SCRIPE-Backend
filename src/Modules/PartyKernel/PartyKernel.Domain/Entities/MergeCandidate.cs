using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// MergeCandidate entity
      /// </summary>
public class MergeCandidate : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid PrimaryPartyId { get; set; }
      public virtual Party PrimaryPartyNavigation { get; set; } = null!;
      public Guid DuplicatePartyId { get; set; }
      public virtual Party DuplicatePartyNavigation { get; set; } = null!;
      public MergeCandidateStatus Status { get; set; }
      public decimal MatchScore { get; set; }
      public string? Reason { get; set; }
      }