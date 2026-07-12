using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// PartyRole entity
      /// </summary>
public class PartyRole : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid PartyId { get; set; }
      public virtual Party PartyNavigation { get; set; } = null!;
      public PartyRoleType RoleType { get; set; }
      public DateTime ValidFrom { get; set; }
      public DateTime? ValidTo { get; set; }
      }