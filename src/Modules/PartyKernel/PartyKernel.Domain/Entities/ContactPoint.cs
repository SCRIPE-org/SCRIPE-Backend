using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// ContactPoint entity
      /// </summary>
public class ContactPoint : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid PartyId { get; set; }
      public virtual Party PartyNavigation { get; set; } = null!;
      public ContactPointType Type { get; set; }
      public string Value { get; set; } =
      null!;
      public bool IsPrimary { get; set; }
      }