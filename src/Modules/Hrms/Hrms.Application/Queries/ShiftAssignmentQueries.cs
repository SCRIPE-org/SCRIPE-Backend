using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public record GetStaffShiftAssignmentsQuery(
    string StaffMemberId,
    DateOnly StartDate,
    DateOnly EndDate,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<List<StaffShiftAssignmentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}
