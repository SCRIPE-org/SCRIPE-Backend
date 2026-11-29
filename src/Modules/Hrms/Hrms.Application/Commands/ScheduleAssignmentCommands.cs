using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

public record CreateScheduleAssignmentCommand(CreateScheduleAssignmentRequest Request) : ICommand<Guid>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ScheduleAssignments:", "Attendance:"];
}

public record UpdateScheduleAssignmentCommand(Guid Id, UpdateScheduleAssignmentRequest Request) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ScheduleAssignments:", "Attendance:"];
}

public record DeleteScheduleAssignmentCommand(Guid Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ScheduleAssignments:", "Attendance:"];
}

public record BulkAssignScheduleCommand(BulkAssignScheduleRequest Request) : ICommand<int>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ScheduleAssignments:", "Attendance:"];
}
