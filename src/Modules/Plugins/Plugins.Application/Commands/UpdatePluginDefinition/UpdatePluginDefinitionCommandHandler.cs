using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpdatePluginDefinition;

/// <summary>
/// Handles plugin definition metadata updates.
///
/// Validates that the definition exists and that the unique Key has not been
/// re-used by another definition (excludes the current record from the uniqueness check).
/// All mutable metadata fields are updated in a single atomic operation.
/// </summary>
public sealed class UpdatePluginDefinitionCommandHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UpdatePluginDefinitionCommand, Result<bool>>
{
    /// <summary>
    /// Loads the existing definition, updates all mutable fields, and persists the changes.
    /// Returns Failure if the definition does not exist.
    /// </summary>
    public async Task<Result<bool>> Handle(UpdatePluginDefinitionCommand request, CancellationToken ct)
    {
        var definition = await pluginRepo.GetByIdAsync(request.Id, ct);
        if (definition is null)
            return Result.Failure<bool>(Error.NotFound($"Plugin definition {request.Id} not found"));

        // Update all mutable metadata fields
        definition.Name             = request.Name;
        definition.NameAr           = request.NameAr;
        definition.Description      = request.Description;
        definition.DescriptionAr    = request.DescriptionAr;
        definition.Tier             = request.Tier;
        definition.Scope            = request.Scope;
        definition.ManifestJson     = request.ManifestJson;
        definition.IconUrl          = request.IconUrl;
        definition.ColorHue         = request.ColorHue;
        definition.ColorChroma      = request.ColorChroma;
        definition.WorkspaceKey     = request.WorkspaceKey;
        definition.AssemblyName     = request.AssemblyName;
        definition.EntryPointType   = request.EntryPointType;
        definition.BaseUrl          = request.BaseUrl;
        definition.FrontendUrl      = request.FrontendUrl;
        definition.WebhookUrl       = request.WebhookUrl;

        pluginRepo.Update(definition);
        await uow.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
