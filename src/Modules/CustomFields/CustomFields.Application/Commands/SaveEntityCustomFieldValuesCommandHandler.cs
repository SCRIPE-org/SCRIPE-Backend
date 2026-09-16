using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for SaveEntityCustomFieldValuesCommand. Runs the same three security
/// gates as GetEntityCustomFieldValuesQueryHandler (registered type, update
/// permission, tenant-scoped existence), then full-replaces every active
/// definition's value: present in the body -> validated and set; absent -> any
/// existing row is nulled in place, never deleted (see design doc §5.3).
/// </summary>
public sealed partial class SaveEntityCustomFieldValuesCommandHandler : IRequestHandler<SaveEntityCustomFieldValuesCommand, Result>
{
    private readonly ICustomFieldValueRepository _values;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ILogger<SaveEntityCustomFieldValuesCommandHandler> _logger;

    private readonly SaveCustomFieldValuesValidator _validator;
    private readonly SaveCustomFieldValuesContextLoader _contextLoader;
    private readonly EntityFieldValueSynchronizer _synchronizer;

    public SaveEntityCustomFieldValuesCommandHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IEntityFieldValueRepository entityFieldValues,
        IEntityFieldValueOptionRepository entityFieldValueOptions,
        IValueTypeHandlerRegistry registry,
        ILogger<SaveEntityCustomFieldValuesCommandHandler> logger,
        ICustomFieldRestrictionResolver restrictions,
        IFieldVisibilityRuleLoader visibilityRules,
        IFieldVisibilityEvaluator visibility)
    {
        _values = values;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _registry = registry;
        _logger = logger;

        _validator = new SaveCustomFieldValuesValidator(
            entityTypes, currentUser, idEncryption, existence, definitions, restrictions, localizer);
        _contextLoader = new SaveCustomFieldValuesContextLoader(
            fieldVersions, fieldOptions, values, entityFieldValues, entityFieldValueOptions,
            visibilityRules, visibility, registry, logger);
        _synchronizer = new EntityFieldValueSynchronizer(
            entityFieldValues, entityFieldValueOptions, registry);
    }

    public async Task<Result> Handle(SaveEntityCustomFieldValuesCommand request, CancellationToken ct)
    {
        var validationResult = await _validator.ValidateAsync(request, ct);
        if (validationResult.IsFailure)
        {
            return validationResult.Error;
        }

        var (entityType, ownerId, definitions, restrictedKeys) = validationResult.Value;

        var loadedContext = await _contextLoader.LoadAsync(
            request.EntityTypeKey, ownerId, definitions, request, ct);

        var versionsByDefinitionId = loadedContext.VersionsByDefinitionId;
        var optionsByVersionId = loadedContext.OptionsByVersionId;
        var existingByFieldId = loadedContext.ExistingByFieldId;
        var existingEntityFieldValueIds = loadedContext.ExistingEntityFieldValueIds;
        var existingChildOptionsByEfvId = loadedContext.ExistingChildOptionsByEfvId;
        var hiddenKeys = loadedContext.HiddenKeys;

        foreach (var definition in definitions)
        {
            if (restrictedKeys.Contains(definition.Key))
            {
                continue;
            }

            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.values.unsupportedType", new { key = definition.Key }]);
            }

            var hasIncomingValue = request.Values.TryGetValue(definition.Key, out var raw);
            object? scalar = null;
            if (hasIncomingValue)
            {
                var (extracted, wasExtractable) = handler.Parse(raw);
                if (!wasExtractable)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.unsupportedType", new { key = definition.Key }]);
                }
                scalar = extracted;
            }

            if (definition.IsRequired && handler.IsEmpty(scalar))
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    _l["customFields.values.required", new { key = definition.Key }]);
            }

            if (hiddenKeys.Contains(definition.Key))
            {
                if (hasIncomingValue)
                {
                    _logger.LogDebug(
                        "Visibility rules: ignored a submitted value for custom field {FieldKey} on "
                            + "{EntityTypeKey}; the field is hidden for this record's current state "
                            + "and its stored value is preserved unchanged.",
                        definition.Key,
                        request.EntityTypeKey);
                }

                continue;
            }

            if (!hasIncomingValue && !existingByFieldId.ContainsKey(definition.Id))
            {
                continue;
            }

            var isNewRow = !existingByFieldId.TryGetValue(definition.Id, out var row);
            row ??= new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.EffectiveTenantId,
                EntityTypeKey = request.EntityTypeKey,
                OwnerEntityId = ownerId,
                CustomFieldId = definition.Id,
            };

            object? validatedScalar = null;
            if (!handler.IsEmpty(scalar))
            {
                var validated = handler.Validate(scalar, definition);
                if (validated.IsFailure)
                {
                    return validated.Error;
                }
                validatedScalar = validated.Value;

                if (handler is IReferenceValidatingValueTypeHandler referenceValidator)
                {
                    var authorized = await referenceValidator.ValidateReferenceAsync(
                        validatedScalar,
                        definition,
                        new ReferenceOwnerContext(entityType.Key, ownerId),
                        ct);
                    if (authorized.IsFailure)
                    {
                        return authorized.Error;
                    }
                    validatedScalar = authorized.Value;
                }
            }

            handler.Write(validatedScalar, row.ToWriter());

            if (isNewRow)
            {
                await _values.AddAsync(row, ct);
            }

            if (versionsByDefinitionId.TryGetValue(definition.Id, out var version))
            {
                await _synchronizer.SyncDualWriteAsync(
                    definition,
                    row,
                    version,
                    validatedScalar,
                    optionsByVersionId,
                    existingEntityFieldValueIds,
                    existingChildOptionsByEfvId,
                    handler,
                    ct);
            }
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase) == true)
        {
            _logger.LogWarning(
                dbEx,
                "Custom field value save hit a unique-constraint conflict for owner {OwnerId} in entity type {EntityTypeKey} -- treating as a benign concurrent-edit race (D17). Inner exception: {InnerExceptionMessage}",
                ownerId, request.EntityTypeKey, dbEx.InnerException?.Message);
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customFieldValue"));
        }

        return Result.Success();
    }
}
