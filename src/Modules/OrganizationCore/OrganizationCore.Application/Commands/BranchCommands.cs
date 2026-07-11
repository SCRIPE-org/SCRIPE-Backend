using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new branch
/// </summary>
public sealed record CreateBranchCommand(
string Name,
Guid BusinessUnitId,
string? TimeZone
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Branches:"];
}

/// <summary>
/// Update an existing branch
/// </summary>
public sealed record UpdateBranchCommand(
    string Id,
    string Name,
    Guid BusinessUnitId,
    string? TimeZone
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Branches:"];
}

/// <summary>
/// Delete a branch (soft delete)
/// </summary>
public sealed record DeleteBranchCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Branches:"];
}
