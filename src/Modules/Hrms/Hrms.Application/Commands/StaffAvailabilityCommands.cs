using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffAvailability
/// </summary>
public sealed record CreateStaffAvailabilityCommand(
string StaffMemberId,
int DayOfWeek,
string StartTime,
string EndTime,
bool IsAvailable
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];
}

/// <summary>
/// Update an existing staffAvailability
/// </summary>
public sealed record UpdateStaffAvailabilityCommand(
    string Id,
    string StaffMemberId,
    int DayOfWeek,
    string StartTime,
    string EndTime,
    bool IsAvailable
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];
}

/// <summary>
/// Delete a staffAvailability (soft delete)
/// </summary>
public sealed record DeleteStaffAvailabilityCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];
}
