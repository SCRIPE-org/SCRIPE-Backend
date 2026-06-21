using AstraFlow.Mediator;

namespace Plugins.Application.Commands.DeactivatePlugin;

/// <summary>Command to temporarily disable a plugin installation without uninstalling it.</summary>
public sealed record DeactivatePluginCommand(Guid InstallationId, Guid TenantId) : ICommand;
