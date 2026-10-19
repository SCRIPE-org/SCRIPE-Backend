using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update mergeCandidate request DTO
/// </summary>
public sealed class UpdateMergeCandidateRequest
{
    [Required]

    public string PrimaryPartyId { get; set; } = string.Empty;

    [Required]

    public string DuplicatePartyId { get; set; } = string.Empty;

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