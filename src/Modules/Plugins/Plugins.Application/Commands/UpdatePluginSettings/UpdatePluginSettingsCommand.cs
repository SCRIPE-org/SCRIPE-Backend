using Core.Application.Common;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpdatePluginSettings;

/// <summary>Command to update the JSON settings configuration for a plugin installation.</summary>
public sealed record UpdatePluginSettingsCommand(Guid InstallationId, Guid TenantId, string SettingsJson) : ICommand;
