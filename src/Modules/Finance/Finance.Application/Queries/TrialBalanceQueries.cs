using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Computes a legal-entity scoped trial balance derived dynamically from posted journal entries.</summary>
public sealed record GetTrialBalanceQuery(
    string LegalEntityId,
    int? FiscalYear = null,
    string? AccountingPeriodId = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? BranchId = null,
    string? DepartmentId = null,
    bool IncludeZeroBalances = false,
    bool IncludeHierarchy = true
) : IQuery<Result<TrialBalanceResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
