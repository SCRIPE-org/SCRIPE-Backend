using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public record GetStaffScheduleAssignmentsQuery(string StaffMemberId) : IQuery<Result<List<StaffScheduleAssignmentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}
