namespace Plugins.Application.Commands.DeprecatePluginDefinition;

/// <summary>
/// Transitions a Published plugin definition to Deprecated status.
/// Deprecated plugins are hidden from the catalog but existing installations remain active.
/// Tenants cannot install deprecated plugins.
/// </summary>
public sealed class DeprecatePluginDefinitionCommandHandler(
    IPluginDefinitionRepository repo,
    IPluginsUnitOfWork uow
) : IRequestHandler<DeprecatePluginDefinitionCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        DeprecatePluginDefinitionCommand request,
        CancellationToken ct
    )
    {
        var definition = await repo.GetByIdAsync(request.Id, ct);
        if (definition is null)
            return Result.Failure<bool>(Error.NotFound("Plugin definition not found"));

        if (definition.Status == PluginStatus.Deprecated)
            return Result.Failure<bool>(
                Error.Validation("Plugin definition is already deprecated")
            );

        if (definition.Status == PluginStatus.Draft)
            return Result.Failure<bool>(
                Error.Validation(
                    "Cannot deprecate a draft plugin definition. It must be published first."
                )
            );

        definition.Status = PluginStatus.Deprecated;
        repo.Update(definition);
        await uow.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
