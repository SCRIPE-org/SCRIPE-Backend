using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffCompetency
/// </summary>
public sealed record CreateStaffCompetencyCommand(
string StaffMemberId,
string CompetencyName,
string Level
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}

/// <summary>
/// Update an existing staffCompetency
/// </summary>
public sealed record UpdateStaffCompetencyCommand(
    string Id,
    string StaffMemberId,
    string CompetencyName,
    string Level
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}

/// <summary>
/// Delete a staffCompetency (soft delete)
/// </summary>
public sealed record DeleteStaffCompetencyCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}
