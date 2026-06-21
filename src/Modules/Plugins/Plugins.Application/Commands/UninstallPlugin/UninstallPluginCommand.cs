using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>Command to soft-delete a plugin installation, transitioning it to Uninstalling status.</summary>
public sealed record UninstallPluginCommand(Guid InstallationId, Guid TenantId) : ICommand;
