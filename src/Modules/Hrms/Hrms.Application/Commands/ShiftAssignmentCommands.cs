using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

public record CreateShiftAssignmentCommand(CreateShiftAssignmentRequest Request) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftAssignments:", "Attendance:"];
}

public record UpdateShiftAssignmentCommand(string Id, UpdateShiftAssignmentRequest Request) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftAssignments:", "Attendance:"];
}

public record DeleteShiftAssignmentCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftAssignments:", "Attendance:"];
}

public record BulkAssignShiftCommand(BulkAssignShiftRequest Request) : ICommand<int>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftAssignments:", "Attendance:"];
}
