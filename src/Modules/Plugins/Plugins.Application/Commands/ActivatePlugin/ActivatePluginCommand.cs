using Core.Application.Cqrs;

namespace Plugins.Application.Commands.ActivatePlugin;

public record ActivatePluginCommand(Guid InstallationId, Guid TenantId) : ICommand;
