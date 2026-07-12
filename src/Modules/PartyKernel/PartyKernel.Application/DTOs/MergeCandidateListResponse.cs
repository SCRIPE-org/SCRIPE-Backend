namespace PartyKernel.Application.DTOs;

/// <summary>
      /// MergeCandidate list response DTO (used in paginated lists)
      /// </summary>
public sealed record MergeCandidateListResponse(
string Id,
string Status,
decimal MatchScore,
string? Reason
);