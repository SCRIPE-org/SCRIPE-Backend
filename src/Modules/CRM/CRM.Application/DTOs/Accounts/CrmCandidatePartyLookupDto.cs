using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Lightweight lookup item representing a candidate PartyKernel organization or person.
/// </summary>
public sealed record CrmCandidatePartyLookupDto(
    string PartyId,
    string LegalNameEn,
    string? LegalNameAr,
    string PartyKind,
    bool IsVerified,
    string? Subtitle = null,
    string? Email = null,
    string? Phone = null
);
