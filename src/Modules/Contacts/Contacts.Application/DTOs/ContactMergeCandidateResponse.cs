namespace Contacts.Application.DTOs;

/// <summary>
/// ContactMergeCandidate detail response DTO
/// </summary>
public sealed record MergeCandidateResponse(
    string Id,
    string PrimaryContactId,
    string DuplicateContactId,
    string Status,
    decimal MatchScore,
    string? Reason,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
