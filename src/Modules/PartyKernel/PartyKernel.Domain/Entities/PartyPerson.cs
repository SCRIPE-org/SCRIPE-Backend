using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
      /// PartyPerson entity
      /// </summary>
public class PartyPerson : AuditableEntity<Guid>, ITenantAwareEntity
      {
      public Guid? TenantId { get; set; }

      public Guid PartyId { get; set; }
      public virtual Party PartyNavigation { get; set; } = null!;
      public string FirstName { get; set; } =
      null!;
      public string LastName { get; set; } =
      null!;
      public DateTime? DateOfBirth { get; set; }
      public bool IsMinor { get; set; }
      }