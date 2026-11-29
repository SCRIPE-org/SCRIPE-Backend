using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetEmploymentContractsByStaffMemberQuery(
    string StaffMemberId
) : IQuery<Result<IReadOnlyList<EmploymentContractResponse>>>;

public sealed record GetEmploymentContractByIdQuery(
    string Id
) : IQuery<Result<EmploymentContractResponse>>;

public sealed record GetExpiringContractsQuery(
    int WithinDays = 30
) : IQuery<Result<IReadOnlyList<EmploymentContractResponse>>>;
