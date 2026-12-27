using Academy.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

/// <summary>
/// Query for Academy Fees &amp; Receivables with strict tenant and branch isolation,
/// authoritative Finance status reconciliation, and multi-currency segregation.
/// </summary>
public sealed record GetAcademyFeesReceivablesQuery(
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? OfferingId = null,
    Guid? PayerContactId = null,
    string? BillingStatus = null,
    bool? OverdueOnly = null,
    string? CurrencyCode = null,
    int Page = 1,
    int PageSize = 50
) : IQuery<Result<AcademyFeesReceivablesResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}
