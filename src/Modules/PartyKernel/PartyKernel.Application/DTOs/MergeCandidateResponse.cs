namespace PartyKernel.Application.DTOs;

/// <summary>
      /// MergeCandidate detail response DTO
      /// </summary>
public sealed record MergeCandidateResponse(
string Id,
Guid PrimaryPartyId,
Guid DuplicatePartyId,
string Status,
decimal MatchScore,
string? Reason,
DateTime CreatedAt,
DateTime? ModifiedAt
);