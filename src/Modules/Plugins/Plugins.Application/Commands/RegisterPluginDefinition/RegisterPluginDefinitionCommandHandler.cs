using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

public class RegisterPluginDefinitionCommandHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<RegisterPluginDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterPluginDefinitionCommand request, CancellationToken ct)
    {
        if (await pluginRepo.KeyExistsAsync(request.Key, null, ct))
            return Result.Failure<Guid>(Error.Conflict($"Plugin key '{request.Key}' already exists"));

        var plugin = new PluginDefinition
        {
            Id = Guid.NewGuid(),
            Key = request.Key,
            Name = request.Name,
            NameAr = request.NameAr,
            Description = request.Description,
            DescriptionAr = request.DescriptionAr,
            Tier = request.Tier,
            Scope = request.Scope,
            Status = PluginStatus.Draft,
            ManifestJson = request.ManifestJson,
            IconUrl = request.IconUrl,
            ColorHue = request.ColorHue,
            ColorChroma = request.ColorChroma,
            WorkspaceKey = request.WorkspaceKey,
            AssemblyName = request.AssemblyName,
            EntryPointType = request.EntryPointType,
            BaseUrl = request.BaseUrl,
            FrontendUrl = request.FrontendUrl,
            WebhookUrl = request.WebhookUrl,
            DeveloperTenantId = request.DeveloperTenantId,
        };

        await pluginRepo.AddAsync(plugin, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success(plugin.Id);
    }
}
