using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new employmentRecord
/// </summary>
public sealed record CreateEmploymentRecordCommand(
string StaffMemberId,
string EmploymentType,
DateTime StartDate,
DateTime? EndDate
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];
}

/// <summary>
/// Update an existing employmentRecord
/// </summary>
public sealed record UpdateEmploymentRecordCommand(
    string Id,
    string StaffMemberId,
    string EmploymentType,
    DateTime StartDate,
    DateTime? EndDate
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];
}

/// <summary>
/// Delete a employmentRecord (soft delete)
/// </summary>
public sealed record DeleteEmploymentRecordCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];
}
