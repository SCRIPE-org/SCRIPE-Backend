using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// PartyOrganization entity
      /// </summary>
public class PartyOrganization : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid PartyId { get; set; }
      public virtual Party PartyNavigation { get; set; } = null!;
      public string LegalName { get; set; } =
      null!;
      public string? TaxId { get; set; }
      }