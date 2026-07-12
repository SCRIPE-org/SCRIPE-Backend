using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// Party entity
      /// </summary>
public class Party : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public PartyType Type { get; set; }
      public string DisplayName { get; set; } =
      null!;
      public Guid? LinkedAdminId { get; set; }
      public Guid? LinkedUserId { get; set; }
      }