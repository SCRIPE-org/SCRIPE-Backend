namespace Contacts.Application.DTOs;

/// <summary>
/// ContactMergeCandidate list response DTO (used in paginated lists)
/// </summary>
public sealed record MergeCandidateListResponse(
    string Id,
    string PrimaryContactId,
    string DuplicateContactId,
    string Status,
    decimal MatchScore,
    string? Reason,
    DateTime CreatedAt
);
