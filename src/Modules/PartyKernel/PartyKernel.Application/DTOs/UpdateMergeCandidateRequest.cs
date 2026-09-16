using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update mergeCandidate request DTO
/// </summary>
public sealed class UpdateMergeCandidateRequest
{
    [Required]

    public Guid PrimaryPartyId { get; set; }

    [Required]

    public Guid DuplicatePartyId { get; set; }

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