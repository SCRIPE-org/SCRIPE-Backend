using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new businessUnit
/// </summary>
public sealed record CreateBusinessUnitCommand(
string Name,
Guid LegalEntityId,
Guid? ParentBusinessUnitId
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}

/// <summary>
/// Update an existing businessUnit
/// </summary>
public sealed record UpdateBusinessUnitCommand(
    string Id,
    string Name,
    Guid LegalEntityId,
    Guid? ParentBusinessUnitId
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}

/// <summary>
/// Delete a businessUnit (soft delete)
/// </summary>
public sealed record DeleteBusinessUnitCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["BusinessUnits:"];
}
