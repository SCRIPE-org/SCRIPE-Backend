using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
      /// Compliances entity - Pure data class.
      /// </summary>
public class Compliances : AuditableEntity<Guid>
      {
      [Required]
      [MaxLength(200)]
      public string Name { get; set; } = null!;

      [MaxLength(500)]
      public string? Description { get; set; }
      }