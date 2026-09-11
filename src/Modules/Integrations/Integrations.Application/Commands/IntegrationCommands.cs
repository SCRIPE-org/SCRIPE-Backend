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
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Integrations.Enabled";
    public string[] CachePrefixesToInvalidate => ["Integrations:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "integrations" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>IntegrationsController</c>.
    /// Known limitation: <see cref="Description"/> is unconditionally assigned by the handler (no
    /// <c>!= null</c> guard), so omitting it clears it rather than leaving it untouched -- same
    /// accepted trade-off already shipped on <c>UpdateAdminCommandHandler</c> and Waves 1-3.
    /// </summary>
    public string RestrictableResource => "integrations";
}

/// <summary>
/// Delete a integration (soft delete)
/// </summary>
public sealed record DeleteIntegrationCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Integrations.Enabled";
    public string[] CachePrefixesToInvalidate => ["Integrations:"];
}
