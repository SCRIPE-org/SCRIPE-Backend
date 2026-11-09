using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="CreateCustomFieldCommand"/>. Validates the target
/// entity-type key against the cross-module registry, enforces per-(tenant,
/// entity-type,key) uniqueness, and stamps the current tenant.
/// </summary>
public sealed class CreateCustomFieldCommandHandler
    : IRequestHandler<CreateCustomFieldCommand, Result<string>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly IFieldRestrictionQuery _fieldRestrictions;
    private readonly ICustomFieldScopePolicy _scopePolicy;
    private readonly IOptionSetRepository? _sets;
    private readonly IOptionSetVersionRepository? _setVersions;
    private readonly IOptionSetItemRepository? _items;
    private readonly CreateCustomFieldValidator _validator;
    private readonly CreateCustomFieldTwinBuilder _twinBuilder;

    public CreateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry,
        IFieldGroupRepository fieldGroups,
        IFieldRestrictionQuery fieldRestrictions,
        ICustomFieldScopePolicy scopePolicy,
        IOptionSetRepository? sets = null,
        IOptionSetVersionRepository? setVersions = null,
        IOptionSetItemRepository? items = null,
        ITenantEncryptionKeyRepository? tenantKeys = null,
        IKeyManagementProvider? platformKeyProvider = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _l = localizer;
        _featureChecker = featureChecker;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
        _fieldGroups = fieldGroups;
        _fieldRestrictions = fieldRestrictions;
        _scopePolicy = scopePolicy;
        _sets = sets;
        _setVersions = setVersions;
        _items = items;

        _validator = new CreateCustomFieldValidator(
            entityTypes,
            registry,
            scopePolicy,
            featureChecker,
            repository,
            idEncryption,
            sets,
            setVersions,
            items,
            fieldGroups,
            fieldRestrictions,
            localizer,
            tenantKeys,
            platformKeyProvider
        );

        _twinBuilder = new CreateCustomFieldTwinBuilder(
            repository,
            fieldDefinitions,
            fieldVersions,
            fieldOptions,
            bundleBuilder,
            registry
        );
    }

    public async Task<Result<string>> Handle(CreateCustomFieldCommand request, CancellationToken ct)
    {
        var validatedResult = await _validator.ValidateAsync(request, ct);
        if (validatedResult.IsFailure)
        {
            return validatedResult.Error;
        }

        var entity = await _twinBuilder.BuildAndStageAsync(request, validatedResult.Value, ct);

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
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        return _idEncryption.Encrypt(entity.Id);
    }
}
