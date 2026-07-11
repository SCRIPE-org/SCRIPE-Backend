using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// Site entity
      /// </summary>
public class Site : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public Guid BranchId { get; set; }
      public virtual Branch BranchNavigation { get; set; } = null!;
      public string? Address { get; set; }
      public string? TimeZone { get; set; }
      }