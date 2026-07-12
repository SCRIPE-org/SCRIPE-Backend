using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// PartyRelationship entity
      /// </summary>
public class PartyRelationship : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid SourcePartyId { get; set; }
      public virtual Party SourcePartyNavigation { get; set; } = null!;
      public Guid TargetPartyId { get; set; }
      public virtual Party TargetPartyNavigation { get; set; } = null!;
      public PartyRelationshipType RelationshipType { get; set; }
      public DateTime ValidFrom { get; set; }
      public DateTime? ValidTo { get; set; }
      }