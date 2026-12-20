using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Lists recorded commercial approval decisions for an opportunity visible to the caller.
/// </summary>
public sealed record GetOpportunityApprovalsQuery(string OpportunityId)
    : IQuery<Result<IReadOnlyList<CrmApprovalDecisionDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
