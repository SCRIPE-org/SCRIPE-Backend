using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpdatePluginSettings;

/// <summary>Command to update the JSON settings configuration for a plugin installation.</summary>
public sealed record UpdatePluginSettingsCommand(Guid InstallationId, Guid TenantId, string SettingsJson) : ICommand, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["PluginSettings:"];
    public string RequiredFeatureName => "Plugins.Enabled";
}
