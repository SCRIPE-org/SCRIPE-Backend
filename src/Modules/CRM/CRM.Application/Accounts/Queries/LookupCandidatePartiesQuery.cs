using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CRM.Application.Accounts.Queries;

public sealed record CrmCandidatePartyLookupDto(
    string PartyId,
    string LegalNameEn,
    string? LegalNameAr,
    string PartyKind,
    bool IsVerified
);

public sealed record LookupCandidatePartiesQuery(
    string? Search = null,
    string? PartyKind = null
) : IRequest<Result<IReadOnlyList<CrmCandidatePartyLookupDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
