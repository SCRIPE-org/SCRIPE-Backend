using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Query to search candidate Contacts records for account or contact linking.
/// </summary>
public sealed record LookupCandidateContactsQuery(string? Search = null, string? CanonicalContactKind = null)
    : IQuery<Result<IReadOnlyList<CrmCandidateContactLookupDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
