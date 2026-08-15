using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new site
/// </summary>
public sealed record CreateSiteCommand(
string Name,
string BranchId,
string? Address,
string? TimeZone
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];
}

/// <summary>
/// Update an existing site
/// </summary>
public sealed record UpdateSiteCommand(
    string Id,
    string Name,
    string BranchId,
    string? Address,
    string? TimeZone
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];
}

/// <summary>
/// Delete a site (soft delete)
/// </summary>
public sealed record DeleteSiteCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Sites:"];
}
