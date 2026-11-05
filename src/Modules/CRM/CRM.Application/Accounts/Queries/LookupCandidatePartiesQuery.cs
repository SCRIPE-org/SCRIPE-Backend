using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CRM.Application.Accounts.Queries;

/// <summary>
/// Lightweight lookup item representing a candidate PartyKernel organization or person.
/// </summary>
public sealed record CrmCandidatePartyLookupDto(
    string PartyId,
    string LegalNameEn,
    string? LegalNameAr,
    string PartyKind,
    bool IsVerified
);

/// <summary>
/// Query to search candidate PartyKernel records for account or contact linking.
/// </summary>
public sealed record LookupCandidatePartiesQuery(
    string? Search = null,
    string? PartyKind = null
) : IRequest<Result<IReadOnlyList<CrmCandidatePartyLookupDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
