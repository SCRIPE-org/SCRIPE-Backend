namespace Plugins.Application.Commands.PublishPluginDefinition;

/// <summary>
/// Transitions a plugin definition from Draft/Approved to Published status.
/// Published plugins appear in the tenant catalog for installation.
/// </summary>
public sealed class PublishPluginDefinitionCommandHandler(
    IPluginDefinitionRepository repo,
    IPluginsUnitOfWork uow
) : IRequestHandler<PublishPluginDefinitionCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        PublishPluginDefinitionCommand request,
        CancellationToken ct
    )
    {
        var definition = await repo.GetByIdAsync(request.Id, ct);
        if (definition is null)
            return Result.Failure<bool>(Error.NotFound("Plugin definition not found"));

        if (definition.Status == PluginStatus.Published)
            return Result.Failure<bool>(Error.Validation("Plugin definition is already published"));

        if (definition.Status == PluginStatus.Deprecated)
            return Result.Failure<bool>(
                Error.Validation(
                    "Cannot publish a deprecated plugin definition. Create a new version instead."
                )
            );

        if (definition.Status == PluginStatus.Suspended)
            return Result.Failure<bool>(
                Error.Validation(
                    "Cannot publish a suspended plugin definition. Resolve the suspension first."
                )
            );

        definition.Status = PluginStatus.Published;
        repo.Update(definition);
        await uow.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
