using System.ComponentModel.DataAnnotations;

namespace Integrations.Domain.Entities;

/// <summary>
      /// Integration entity - Pure data class.
      /// </summary>
public class Integration : AuditableEntity<Guid>
      {
      [Required]
      [MaxLength(200)]
      public string Name { get; set; } = null!;

      [MaxLength(500)]
      public string? Description { get; set; }
      }