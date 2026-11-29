using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Encapsulates entity instantiation, blueprint-twin bundle construction,
/// option set version materialization, and repository staging
/// for <see cref="CreateCustomFieldCommandHandler"/>.
/// </summary>
internal sealed class CreateCustomFieldTwinBuilder
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateCustomFieldTwinBuilder"/> class.
    /// </summary>
    /// <param name="repository">The custom field repository.</param>
    /// <param name="fieldDefinitions">The field definition repository.</param>
    /// <param name="fieldVersions">The field version repository.</param>
    /// <param name="fieldOptions">The field option repository.</param>
    /// <param name="bundleBuilder">The bundle builder service for twin materialization.</param>
    /// <param name="registry">The value type handler registry.</param>
    public CreateCustomFieldTwinBuilder(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry
    )
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
    }

    /// <summary>
    /// Builds the custom field entity and its associated twin definition bundle, staging all entities in their repositories.
    /// </summary>
    /// <param name="request">The creation command request.</param>
    /// <param name="context">The validated context containing resolved options, tenant, and group information.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The newly instantiated and staged <see cref="CustomField"/> entity.</returns>
    public async Task<CustomField> BuildAndStageAsync(
        CreateCustomFieldCommand request,
        CreateCustomFieldValidatedContext context,
        CancellationToken ct
    )
    {
        var resolvedOptions = request.Options;
        var resolvedOptionsAr = request.OptionsAr;
        if (context.ResolvedOptionSetVersionId is not null && context.OptionSetItems is not null)
        {
            var enList = context.OptionSetItems.Select(x => x.LabelEn).ToArray();
            var arList = context.OptionSetItems.Select(x => x.LabelAr ?? x.LabelEn).ToArray();
            resolvedOptions = string.Join("\n", enList);
            resolvedOptionsAr = string.Join("\n", arList);
        }

        var entity = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = context.ResolvedTenantId,
            IsGloballyAvailable = context.IsGloballyAvailable,
            EntityTypeKey = request.EntityTypeKey,
            Key = request.Key,
            LabelEn = request.LabelEn,
            LabelAr = request.LabelAr,
            PlaceholderEn = request.PlaceholderEn,
            PlaceholderAr = request.PlaceholderAr,
            ValueType = request.ValueType,
            IsRequired = request.IsRequired,
            Options = _registry.OwnsOptions(request.ValueType) ? resolvedOptions : null,
            OptionsAr = _registry.OwnsOptions(request.ValueType) ? resolvedOptionsAr : null,
            ValidatorKind = request.ValidatorKind,
            ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam)
                ? null
                : request.ValidatorParam,
            ReferenceTargetEntityTypeKey = context.ReferenceTargetEntityTypeKey,
            SortOrder = request.SortOrder,
            IsActive = true,
            Sensitivity = request.Sensitivity,
            IsExportable = request.IsExportable,
            CreatedAt = DateTime.UtcNow,
        };

        await _repository.AddAsync(entity, ct);

        var bundle = _bundleBuilder.Build(entity);
        bundle.Definition.FieldGroupId = context.ResolvedFieldGroupId;

        if (context.ResolvedOptionSetVersionId is not null && context.OptionSetItems is not null)
        {
            bundle.Version.OptionSetVersionId = context.ResolvedOptionSetVersionId;
            var materializedOptions = new List<FieldOption>();
            for (var i = 0; i < context.OptionSetItems.Count; i++)
            {
                var item = context.OptionSetItems[i];
                materializedOptions.Add(
                    new FieldOption
                    {
                        Id = Guid.NewGuid(),
                        TenantId = context.ResolvedTenantId,
                        FieldVersionId = bundle.Version.Id,
                        OptionSetItemId = item.Id,
                        Key = item.Key,
                        LabelEn = item.LabelEn,
                        LabelAr = item.LabelAr,
                        Color = item.Color,
                        IconKey = item.IconKey,
                        SortOrder = i,
                        Status = item.Status,
                        ConcurrencyStamp = Guid.NewGuid(),
                    }
                );
            }
            bundle = new FieldDefinitionBundle(
                bundle.Definition,
                bundle.Version,
                materializedOptions
            );
        }

        await _fieldDefinitions.AddAsync(bundle.Definition, ct);
        await _fieldVersions.AddAsync(bundle.Version, ct);
        foreach (var option in bundle.Options)
        {
            await _fieldOptions.AddAsync(option, ct);
        }

        return entity;
    }
}
