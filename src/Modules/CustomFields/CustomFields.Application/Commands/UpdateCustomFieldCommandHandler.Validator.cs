using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

public sealed partial class UpdateCustomFieldCommandHandler
{
    /// <summary>
    /// Context containing validated custom field entity, normalized reference target, blueprint twin, and field group ID.
    /// </summary>
    /// <param name="Entity">The loaded custom field entity.</param>
    /// <param name="ReferenceTargetEntityTypeKey">Normalized reference target entity type key, if applicable.</param>
    /// <param name="Twin">The associated blueprint twin definition, if found.</param>
    /// <param name="ResolvedFieldGroupId">The resolved field group identifier or null if unassigned.</param>
    private sealed record UpdateCustomFieldValidatedContext(
        CustomField Entity,
        string? ReferenceTargetEntityTypeKey,
        FieldDefinition? Twin,
        Guid? ResolvedFieldGroupId);

    /// <summary>
    /// Encapsulates permission verification, input validation, scope validation,
    /// field group validation, draft locking, Tier 1 security, and visibility rule invariant
    /// pre-checks for <see cref="UpdateCustomFieldCommandHandler"/>.
    /// </summary>
    private sealed class UpdateCustomFieldValidator
    {
        private readonly ICustomFieldRepository _repository;
        private readonly IFieldDefinitionRepository _fieldDefinitions;
        private readonly IFieldVersionRepository _fieldVersions;
        private readonly IIdEncryptionService _idEncryption;
        private readonly ICurrentUser _currentUser;
        private readonly ILocalizer _l;
        private readonly IValueTypeHandlerRegistry _registry;
        private readonly IFieldGroupRepository _fieldGroups;
        private readonly IEntityTypeRegistry _entityTypes;
        private readonly IFieldRestrictionQuery _fieldRestrictions;
        private readonly IFieldVisibilityRuleLoader _visibilityRules;
        private readonly ICustomFieldScopePolicy _scopePolicy;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateCustomFieldValidator"/> class.
        /// </summary>
        public UpdateCustomFieldValidator(
            ICustomFieldRepository repository,
            IFieldDefinitionRepository fieldDefinitions,
            IFieldVersionRepository fieldVersions,
            IIdEncryptionService idEncryption,
            ICurrentUser currentUser,
            ILocalizer localizer,
            IValueTypeHandlerRegistry registry,
            IFieldGroupRepository fieldGroups,
            IEntityTypeRegistry entityTypes,
            IFieldRestrictionQuery fieldRestrictions,
            IFieldVisibilityRuleLoader visibilityRules,
            ICustomFieldScopePolicy scopePolicy)
        {
            _repository = repository;
            _fieldDefinitions = fieldDefinitions;
            _fieldVersions = fieldVersions;
            _idEncryption = idEncryption;
            _currentUser = currentUser;
            _l = localizer;
            _registry = registry;
            _fieldGroups = fieldGroups;
            _entityTypes = entityTypes;
            _fieldRestrictions = fieldRestrictions;
            _visibilityRules = visibilityRules;
            _scopePolicy = scopePolicy;
        }

        /// <summary>
        /// Validates permissions, entity existence, immutability constraints, and scope.
        /// </summary>
        /// <param name="request">The incoming update command request.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>A validated context result, or an authorization/validation error.</returns>
        public async Task<Result<UpdateCustomFieldValidatedContext>> ValidateAsync(
            UpdateCustomFieldCommand request,
            CancellationToken ct)
    {
        if (!_currentUser.HasPermission("custom-fields.update"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.forbiddenUpdate"]);
        }

        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var scope = _scopePolicy.ResolveExistingScope(entity);
        if (!scope.CanManage)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var immutableScope = _scopePolicy.ValidateUpdateScope(
            entity, request.Scope, request.IsGlobal);
        if (immutableScope.IsFailure)
        {
            return immutableScope.Error;
        }

        var optionsError = _registry.ValidateOptionsOwnership(entity.ValueType, request.Options, _l);
        if (optionsError is not null)
        {
            return optionsError;
        }

        var validatorError = ValidatorKindOwnership.ValidateValidator(
            entity.ValueType, request.ValidatorKind, request.ValidatorParam, _l);
        if (validatorError is not null)
        {
            return validatorError;
        }

        var referenceTarget = _registry.NormalizeTargetEntityType(
            entity.ValueType, request.ReferenceTargetEntityTypeKey, _l);
        if (referenceTarget.IsFailure)
        {
            return referenceTarget.Error;
        }

        Guid? resolvedFieldGroupId = null;
        if (!string.IsNullOrEmpty(request.FieldGroupId))
        {
            var decryptedGroupId = _idEncryption.TryDecrypt(request.FieldGroupId);
            if (decryptedGroupId is null || decryptedGroupId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]);
            }

            var group = await _fieldGroups.GetByIdAsync(decryptedGroupId.Value, ct);
            if (group is null || group.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.TenantId.HasValue && group.TenantId != entity.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.EntityTypeKey != entity.EntityTypeKey)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.groups.entityTypeMismatch"]);
            }

            resolvedFieldGroupId = group.Id;
        }

        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is null && !string.IsNullOrEmpty(request.FieldGroupId))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict, _l["customFields.groups.fieldGroupRequiresDefinition"]);
        }

        if (twin is not null)
        {
            var versionsForLock = await _fieldVersions.GetByDefinitionIdsAsync([twin.Id], ct);
            if (versionsForLock.Any(v => v.Status == FieldVersionStatus.Draft)
                && versionsForLock.Any(v => v.Status == FieldVersionStatus.Published))
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict, _l["customFields.versions.editBlockedByOpenDraft"]);
            }
        }

        if (request.IsRequired)
        {
            var resource = _entityTypes.Get(entity.EntityTypeKey)?.PermissionResource;
            if (resource is not null)
            {
                var restrictedElsewhere = await _fieldRestrictions.GetFieldsRestrictedByAnyoneAsync(
                    resource, ct);
                if (restrictedElsewhere.Contains(entity.Key))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.requiredFieldIsRestricted", new { key = entity.Key }]);
                }
            }
        }

        var becomingRequired = request.IsRequired && !entity.IsRequired;
        var becomingInactive = !request.IsActive && entity.IsActive;
        if (becomingRequired || becomingInactive)
        {
            var siblings = await _repository.GetActiveByEntityTypeAsync(entity.EntityTypeKey, ct);
            var rules = await _visibilityRules.LoadAsync(siblings, null, ct);

            if (becomingRequired
                && rules.Any(r => string.Equals(
                    r.TargetFieldKey, entity.Key, StringComparison.OrdinalIgnoreCase)))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.visibilityRules.cannotRequireRuledField", new { key = entity.Key }]);
            }

            if (becomingInactive)
            {
                var dependents = rules
                    .Where(r => FieldVisibilityExpression.TryParse(r.ExpressionJson, out var expression, out _)
                        && string.Equals(
                            expression!.VisibleWhen.FieldKey, entity.Key, StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.TargetFieldKey)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (dependents.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.visibilityRules.operandStillInUse",
                            new { key = entity.Key, fields = string.Join(", ", dependents) }]);
                }
            }
        }

        return new UpdateCustomFieldValidatedContext(
            entity,
            referenceTarget.Value,
            twin,
            resolvedFieldGroupId);
    }
}
}

