using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

/// <summary>
/// Handles plugin definition registration. Validates key uniqueness,
/// validates the manifest JSON structure and required fields,
/// maps all metadata fields, and persists the new definition in Draft status.
/// </summary>
public sealed class RegisterPluginDefinitionCommandHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<RegisterPluginDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RegisterPluginDefinitionCommand request,
        CancellationToken ct
    )
    {
        if (await pluginRepo.KeyExistsAsync(request.Key, null, ct))
            return Result.Failure<Guid>(
                Error.Conflict($"Plugin key '{request.Key}' already exists")
            );

        // G13: Validate manifest JSON structure
        if (!string.IsNullOrWhiteSpace(request.ManifestJson))
        {
            JsonDocument? manifest = null;
            try
            {
                manifest = JsonDocument.Parse(request.ManifestJson);
            }
            catch (JsonException ex)
            {
                return Result.Failure<Guid>(
                    Error.Validation($"ManifestJson is not valid JSON: {ex.Message}")
                );
            }

            // Validate required fields: 'name' and 'version' must be present
            var root = manifest.RootElement;
            if (!root.TryGetProperty("name", out _))
                return Result.Failure<Guid>(
                    Error.Validation("ManifestJson is missing required field 'name'.")
                );

            if (!root.TryGetProperty("version", out _))
                return Result.Failure<Guid>(
                    Error.Validation("ManifestJson is missing required field 'version'.")
                );

            manifest.Dispose();
        }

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
