using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new businessUnit
/// </summary>
public sealed record CreateBusinessUnitCommand(
string Name,
string LegalEntityId,
string? ParentBusinessUnitId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}

/// <summary>
/// Update an existing businessUnit
/// </summary>
public sealed record UpdateBusinessUnitCommand(
    string Id,
    string Name,
    string LegalEntityId,
    string? ParentBusinessUnitId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}

/// <summary>
/// Delete a businessUnit (soft delete)
/// </summary>
public sealed record DeleteBusinessUnitCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}
