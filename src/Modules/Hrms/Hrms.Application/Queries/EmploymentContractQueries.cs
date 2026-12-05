using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetEmploymentContractsByStaffMemberQuery(
    string StaffMemberId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<EmploymentContractResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed record GetEmploymentContractByIdQuery(string Id)
    : IQuery<Result<EmploymentContractResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed record GetExpiringContractsQuery(
    int WithinDays = 30,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<EmploymentContractResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}
