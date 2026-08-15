using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create mergeCandidate request DTO
/// </summary>
public sealed class CreateMergeCandidateRequest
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

}