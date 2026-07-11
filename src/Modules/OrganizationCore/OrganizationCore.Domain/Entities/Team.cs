using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// Team entity
      /// </summary>
public class Team : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public Guid DepartmentId { get; set; }
      public virtual Department DepartmentNavigation { get; set; } = null!;
      }