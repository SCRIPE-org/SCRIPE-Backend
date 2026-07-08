using System.ComponentModel.DataAnnotations;

namespace Media.Domain.Entities;

/// <summary>
      /// Medias entity - Pure data class.
      /// </summary>
public class Medias : AuditableEntity<Guid>
      {
      [Required]
      [MaxLength(200)]
      public string Name { get; set; } = null!;

      [MaxLength(500)]
      public string? Description { get; set; }
      }