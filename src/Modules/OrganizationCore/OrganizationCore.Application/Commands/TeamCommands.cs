using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new team
/// </summary>
public sealed record CreateTeamCommand(
string Name,
string DepartmentId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}

/// <summary>
/// Update an existing team
/// </summary>
public sealed record UpdateTeamCommand(
    string Id,
    string Name,
    string DepartmentId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}

/// <summary>
/// Delete a team (soft delete)
/// </summary>
public sealed record DeleteTeamCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}
