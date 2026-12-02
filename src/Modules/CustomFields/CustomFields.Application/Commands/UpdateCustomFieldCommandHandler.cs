using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateCustomFieldCommand"/>. Updates display/behaviour
/// metadata only — the entity-type key and machine key are immutable after
/// creation to keep already-stored values addressable.
/// </summary>
public sealed partial class UpdateCustomFieldCommandHandler
    : IRequestHandler<UpdateCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IFieldRestrictionQuery _fieldRestrictions;
    private readonly IFieldVisibilityRuleLoader _visibilityRules;
    private readonly ICustomFieldScopePolicy _scopePolicy;
    private readonly UpdateCustomFieldValidator _validator;
    private readonly UpdateCustomFieldTwinMirror _twinMirror;

    public UpdateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IValueTypeHandlerRegistry registry,
        IFieldGroupRepository fieldGroups,
        IEntityTypeRegistry entityTypes,
        IFieldRestrictionQuery fieldRestrictions,
        IFieldVisibilityRuleLoader visibilityRules,
        ICustomFieldScopePolicy scopePolicy,
        ITenantEncryptionKeyRepository? tenantKeys = null,
        IKeyManagementProvider? platformKeyProvider = null
    )
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _registry = registry;
        _fieldGroups = fieldGroups;
        _entityTypes = entityTypes;
        _fieldRestrictions = fieldRestrictions;
        _visibilityRules = visibilityRules;
        _scopePolicy = scopePolicy;

        _validator = new UpdateCustomFieldValidator(
            repository,
            fieldDefinitions,
            fieldVersions,
            idEncryption,
            currentUser,
            localizer,
            registry,
            fieldGroups,
            entityTypes,
            fieldRestrictions,
            visibilityRules,
            scopePolicy,
            tenantKeys,
            platformKeyProvider
        );

        _twinMirror = new UpdateCustomFieldTwinMirror(
            fieldDefinitions,
            fieldVersions,
            fieldOptions,
            registry
        );
    }

    public async Task<Result> Handle(UpdateCustomFieldCommand request, CancellationToken ct)
    {
        var validatedResult = await _validator.ValidateAsync(request, ct);
        if (validatedResult.IsFailure)
        {
            return validatedResult.Error;
        }

        var validated = validatedResult.Value;
        var entity = validated.Entity;

        entity.LabelEn = request.LabelEn;
        entity.LabelAr = request.LabelAr;
        entity.PlaceholderEn = request.PlaceholderEn;
        entity.PlaceholderAr = request.PlaceholderAr;
        entity.IsRequired = request.IsRequired;
        entity.Options = _registry.OwnsOptions(entity.ValueType) ? request.Options : null;
        entity.OptionsAr = _registry.OwnsOptions(entity.ValueType) ? request.OptionsAr : null;
        entity.ValidatorKind = request.ValidatorKind;
        entity.ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam)
            ? null
            : request.ValidatorParam;
        entity.ReferenceTargetEntityTypeKey = validated.ReferenceTargetEntityTypeKey;
        entity.SortOrder = request.SortOrder;
        entity.Sensitivity = request.Sensitivity;
        entity.IsExportable = request.IsExportable;
        entity.IsActive = request.IsActive;

        await _twinMirror.MirrorAsync(entity, validated.Twin, validated.ResolvedFieldGroupId, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
