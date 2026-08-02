using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Integrations.Application.Commands;

/// <summary>
/// Create a new integration
/// </summary>
public sealed record CreateIntegrationCommand(
string Name,
string? Description
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Integrations.Enabled";
    public string[] CachePrefixesToInvalidate => ["Integrations:"];
}

/// <summary>
/// Update an existing integration
/// </summary>
public sealed record UpdateIntegrationCommand(
string Id,
string Name,
string? Description,
bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Integrations.Enabled";
    public string[] CachePrefixesToInvalidate => ["Integrations:"];
}

/// <summary>
/// Delete a integration (soft delete)
/// </summary>
public sealed record DeleteIntegrationCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Integrations.Enabled";
    public string[] CachePrefixesToInvalidate => ["Integrations:"];
}
