using Core.Application.Messaging;
using Core.Application.Caching;

namespace Compliance.Application.Commands;

/// <summary>
/// Create a new compliances
/// </summary>
public sealed record CreateCompliancesCommand(
string Name,
string? Description
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Compliances:"];
}

/// <summary>
/// Update an existing compliances
/// </summary>
public sealed record UpdateCompliancesCommand(
string Id,
string Name,
string? Description,
bool IsActive
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Compliances:"];
}

/// <summary>
/// Delete a compliances (soft delete)
/// </summary>
public sealed record DeleteCompliancesCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Compliances:"];
}
