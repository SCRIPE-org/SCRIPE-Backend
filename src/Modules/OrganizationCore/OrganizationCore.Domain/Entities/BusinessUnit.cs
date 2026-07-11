using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// BusinessUnit entity
      /// </summary>
public class BusinessUnit : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public Guid LegalEntityId { get; set; }
      public virtual LegalEntity LegalEntityNavigation { get; set; } = null!;
      public Guid? ParentBusinessUnitId { get; set; }
      public virtual BusinessUnit? ParentBusinessUnitNavigation { get; set; }
      }