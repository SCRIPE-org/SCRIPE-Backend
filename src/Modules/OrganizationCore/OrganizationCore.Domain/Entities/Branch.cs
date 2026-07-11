using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// Branch entity
      /// </summary>
public class Branch : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public Guid BusinessUnitId { get; set; }
      public virtual BusinessUnit BusinessUnitNavigation { get; set; } = null!;
      public string? TimeZone { get; set; }
      }