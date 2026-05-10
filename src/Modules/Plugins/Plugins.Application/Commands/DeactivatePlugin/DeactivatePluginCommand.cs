using Core.Application.Cqrs;

namespace Plugins.Application.Commands.DeactivatePlugin;

public record DeactivatePluginCommand(Guid InstallationId, Guid TenantId) : ICommand;
