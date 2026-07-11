using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// Department entity
      /// </summary>
public class Department : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public Guid BranchId { get; set; }
      public virtual Branch BranchNavigation { get; set; } = null!;
      public Guid? ParentDepartmentId { get; set; }
      public virtual Department? ParentDepartmentNavigation { get; set; }
      }