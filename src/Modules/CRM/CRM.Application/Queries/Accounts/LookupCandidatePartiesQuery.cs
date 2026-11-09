using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Query to search candidate PartyKernel records for account or contact linking.
/// </summary>
public sealed record LookupCandidatePartiesQuery(string? Search = null, string? PartyKind = null)
    : IQuery<Result<IReadOnlyList<CrmCandidatePartyLookupDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
