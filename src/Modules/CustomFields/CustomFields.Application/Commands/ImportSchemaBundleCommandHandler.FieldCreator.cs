using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Encapsulates field entity instantiation, blueprint-twin bundle construction,
/// and repository staging for <see cref="ImportSchemaBundleCommandHandler"/>.
/// </summary>
internal sealed class ImportSchemaBundleFieldCreator
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;

    public ImportSchemaBundleFieldCreator(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry)
    {
        _fields = fields;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
    }

    public async Task CreateFieldAsync(PreparedField field, Guid fieldGroupId, CancellationToken ct)
    {
        var def = field.Source;

        var entity = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = field.FieldTenantId,
            IsGloballyAvailable = field.IsGloballyAvailable,
            EntityTypeKey = field.CanonicalEntityTypeKey,
            Key = def.Key,
            LabelEn = def.LabelEn,
            LabelAr = def.LabelAr,
            PlaceholderEn = def.PlaceholderEn,
            PlaceholderAr = def.PlaceholderAr,
            ValueType = def.ValueType,
            IsRequired = def.IsRequired,
            Options = _registry.OwnsOptions(def.ValueType) ? def.Options : null,
            OptionsAr = _registry.OwnsOptions(def.ValueType) ? def.OptionsAr : null,
            ValidatorKind = def.ValidatorKind,
            ValidatorParam = string.IsNullOrWhiteSpace(def.ValidatorParam) ? null : def.ValidatorParam,
            ReferenceTargetEntityTypeKey = field.NormalizedReferenceTarget,
            SortOrder = def.SortOrder,
            IsActive = def.IsActive,
            Sensitivity = def.Sensitivity,
            IsExportable = def.IsExportable,
            CreatedAt = DateTime.UtcNow,
        };

        await _fields.AddAsync(entity, ct);

        var fieldBundle = _bundleBuilder.Build(entity);
        fieldBundle.Definition.FieldGroupId = fieldGroupId;
        await _fieldDefinitions.AddAsync(fieldBundle.Definition, ct);
        await _fieldVersions.AddAsync(fieldBundle.Version, ct);
        foreach (var option in fieldBundle.Options)
        {
            await _fieldOptions.AddAsync(option, ct);
        }
    }
}
