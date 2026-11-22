using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
public sealed partial class SaveEntityCustomFieldValuesCommandHandler
    : IRequestHandler<SaveEntityCustomFieldValuesCommand, Result>
{
    private readonly ICustomFieldValueRepository _values;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ILogger<SaveEntityCustomFieldValuesCommandHandler> _logger;

    private readonly IFieldEncryptionService? _fieldEncryption;
    private readonly ITenantEncryptionKeyRepository? _tenantKeys;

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
        IFieldVisibilityEvaluator visibility,
        IFieldEncryptionService? fieldEncryption = null,
        ITenantEncryptionKeyRepository? tenantKeys = null
    )
    {
        _values = values;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _registry = registry;
        _logger = logger;
        _fieldEncryption = fieldEncryption;
        _tenantKeys = tenantKeys;

        _validator = new SaveCustomFieldValuesValidator(
            entityTypes,
            currentUser,
            idEncryption,
            existence,
            definitions,
            restrictions,
            localizer,
            tenantKeys
        );
        _contextLoader = new SaveCustomFieldValuesContextLoader(
            fieldVersions,
            fieldOptions,
            values,
            entityFieldValues,
            entityFieldValueOptions,
            visibilityRules,
            visibility,
            registry,
            logger
        );
        _synchronizer = new EntityFieldValueSynchronizer(
            entityFieldValues,
            entityFieldValueOptions,
            registry,
            fieldEncryption
        );
    }

    public async Task<Result> Handle(
        SaveEntityCustomFieldValuesCommand request,
        CancellationToken ct
    )
    {
        var validationResult = await _validator.ValidateAsync(request, ct);
        if (validationResult.IsFailure)
        {
            return validationResult.Error;
        }

        var (entityType, ownerId, definitions, restrictedKeys, canViewSensitive) =
            validationResult.Value;

        var loadedContext = await _contextLoader.LoadAsync(
            request.EntityTypeKey,
            ownerId,
            definitions,
            request,
            ct
        );

        var processResult = await ProcessDefinitionsAsync(
            request,
            entityType,
            ownerId,
            definitions,
            restrictedKeys,
            canViewSensitive,
            loadedContext,
            ct
        );

        if (processResult.IsFailure)
        {
            return processResult;
        }

        return await SaveChangesWithConflictHandlingAsync(ownerId, request.EntityTypeKey, ct);
    }

    private async Task<Result> SaveChangesWithConflictHandlingAsync(
        Guid ownerId,
        string entityTypeKey,
        CancellationToken ct
    )
    {
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains(
                    "UNIQUE",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "duplicate",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "unique constraint",
                    StringComparison.OrdinalIgnoreCase
                ) == true
            )
        {
            _logger.LogWarning(
                dbEx,
                "Custom field value save hit a unique-constraint conflict for owner {OwnerId} in entity type {EntityTypeKey} -- treating as a benign concurrent-edit race (D17). Inner exception: {InnerExceptionMessage}",
                ownerId,
                entityTypeKey,
                dbEx.InnerException?.Message
            );
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customFieldValue"));
        }

        return Result.Success();
    }
}
