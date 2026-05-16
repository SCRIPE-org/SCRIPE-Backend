using AstraFlow.Mediator;

namespace Plugins.Application.Commands.DeactivatePlugin;

/// <summary>Command to temporarily disable a plugin installation without uninstalling it.</summary>
public record DeactivatePluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>;
