using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Lightweight lookup item representing a candidate Contacts organization or person.
/// </summary>
public sealed record CrmCandidateContactLookupDto(
    string CanonicalContactId,
    string LegalNameEn,
    string? LegalNameAr,
    string CanonicalContactKind,
    bool IsVerified,
    string? Subtitle = null,
    string? Email = null,
    string? Phone = null
);
