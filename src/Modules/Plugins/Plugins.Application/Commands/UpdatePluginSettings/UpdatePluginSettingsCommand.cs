using Core.Application.Common;
using Core.Application.Cqrs;

namespace Plugins.Application.Commands.UpdatePluginSettings;

public record UpdatePluginSettingsCommand(Guid InstallationId, Guid TenantId, string SettingsJson) : ICommand;
