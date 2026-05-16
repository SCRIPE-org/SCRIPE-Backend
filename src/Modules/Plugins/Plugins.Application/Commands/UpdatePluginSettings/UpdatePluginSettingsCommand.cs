using Core.Application.Common;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpdatePluginSettings;

public record UpdatePluginSettingsCommand(Guid InstallationId, Guid TenantId, string SettingsJson) : IRequest<Result>;
