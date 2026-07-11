using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
      /// LegalEntity entity
      /// </summary>
public class LegalEntity : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public string Name { get; set; } =
      null!;
      public string? RegistrationNumber { get; set; }
      public string Country { get; set; } =
      null!;
      public string? DefaultTimeZone { get; set; }
      }