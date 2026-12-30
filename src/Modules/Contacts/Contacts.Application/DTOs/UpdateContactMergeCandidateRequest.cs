using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update contactMergeCandidate request DTO
/// </summary>
public sealed class UpdateMergeCandidateRequest
{
    [Required]
    public string PrimaryContactId { get; set; } = string.Empty;

    [Required]
    public string DuplicateContactId { get; set; } = string.Empty;

    [Required]
    public MergeCandidateStatus Status { get; set; }

    [Required]
    public decimal MatchScore { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
