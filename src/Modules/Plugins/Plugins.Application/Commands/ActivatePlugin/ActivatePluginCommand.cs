using AstraFlow.Mediator;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>Command to re-activate a disabled plugin installation.</summary>
public record ActivatePluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>;
