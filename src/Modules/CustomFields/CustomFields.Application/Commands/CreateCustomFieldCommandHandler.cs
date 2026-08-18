using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Handler for <see cref="CreateCustomFieldCommand"/>. Validates the target
/// entity-type key against the cross-module registry, enforces per-(tenant,
/// entity-type,key) uniqueness, and stamps the current tenant.
/// </summary>
public sealed class CreateCustomFieldCommandHandler : IRequestHandler<CreateCustomFieldCommand, Result<string>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;

    public CreateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
    }

    public async Task<Result<string>> Handle(CreateCustomFieldCommand request, CancellationToken ct)
    {
        // The entity-type key must be a registered, valid cross-module key -- checked
        // before the quota below so an unknown key fails with the right error instead
        // of a quota message that has nothing to do with the actual problem.
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        // Wave 2 Step 2.4 (ruling D1): request.ValueType is a client-supplied enum, and
        // System.Text.Json's globally-registered JsonStringEnumConverter (ServiceExtensions.cs)
        // is constructed with no arguments -- AllowIntegerValues defaults to true. For a JSON
        // number token, STJ's enum converter casts the raw integer straight onto the enum's
        // underlying type without checking CLR enum-member membership, so a body like
        // {"valueType": 999, ...} deserializes successfully into an out-of-range
        // CustomFieldValueType and reaches this handler untouched -- confirmed end-to-end by
        // this task's own investigation, not assumed (see d1-report.md). CreateCustomFieldRequest.cs
        // carries no [EnumDataType]-style guard to catch it earlier either. Left unchecked, the
        // options-ownership gate below is not a substitute: OwnsOptions/TryGet degrades
        // gracefully to false for an unmapped type (by design, same posture as every other real
        // consumer in this module), so a caller that sends no Options for a bogus ValueType would
        // otherwise sail straight through to persistence. Explicit, intentional check here --
        // same TryGet-not-Get discipline SaveEntityCustomFieldValuesCommandHandler.cs already
        // established (M-1) -- instead of relying on an implicit side effect of JSON converter
        // configuration that could change out from under this.
        if (!_registry.TryGet(request.ValueType, out var handler) || handler is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unsupportedValueType", new { valueType = request.ValueType }]);
        }

        // IsGlobal is a client-supplied override -- re-check server-side authority
        // before honoring it. Never trust the flag alone: a tenant-scoped caller
        // sending IsGlobal=true is either a stale UI or a deliberate attempt to
        // leak a definition into every other tenant, and the frontend's own gating
        // (only ever rendering the control for a Super Admin) is not a security
        // boundary on its own.
        if (request.IsGlobal && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.globalRequiresSuperAdmin"]);
        }

        // Global definitions (TenantId == null) are inherited by every tenant and
        // consume no single tenant's quota -- either because there's no ambient
        // tenant to begin with (platform context, the pre-existing CF7 behavior),
        // or because a Super Admin explicitly requested Global despite currently
        // being inside a specific tenant's context (X-Tenant-Context). Resolved
        // once here so the quota check below and the entity construction further
        // down can't drift against each other.
        var resolvedTenantId = request.IsGlobal ? null : _currentUser.TenantId;

        if (resolvedTenantId is { } tenantId)
        {
            var maxFields = await _featureChecker.GetLimitAsync(tenantId, "CustomFields.Fields.MaxPerTenant", ct);
            if (maxFields >= 0)
            {
                var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
                if (currentCount >= maxFields)
                {
                    return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum custom fields limit reached ({maxFields}).");
                }
            }
        }

        // Select fields must ship their allowed options; non-Select fields must not.
        // Wave 2 Step 2.1 Task 9: routed through the ONE shared, registry-driven check
        // (SelectOptionsOwnership.ValidateOptionsOwnership) both this handler and
        // UpdateCustomFieldCommandHandler now call, instead of each keeping its own
        // hand-copied version of the same two conditions.
        var optionsError = _registry.ValidateOptionsOwnership(request.ValueType, request.Options, _l);
        if (optionsError is not null)
        {
            return optionsError;
        }

        // Wave 2 Step 2.5 Task 2 (D4): a validator may only be attached to a
        // Text field, and only a member of the closed ValidatorKind enum.
        // Create reads request.ValueType -- there is no persisted entity yet.
        var validatorError = ValidatorKindOwnership.ValidateValidator(
            request.ValueType, request.ValidatorKind, request.ValidatorParam, _l);
        if (validatorError is not null)
        {
            return validatorError;
        }

        // Uniqueness is scoped per (tenant, entity-type, key) — tenant applied by the DbContext filter.
        if (await _repository.KeyExistsAsync(request.EntityTypeKey, request.Key, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId,
            EntityTypeKey = request.EntityTypeKey,
            Key = request.Key,
            LabelEn = request.LabelEn,
            LabelAr = request.LabelAr,
            PlaceholderEn = request.PlaceholderEn,
            PlaceholderAr = request.PlaceholderAr,
            ValueType = request.ValueType,
            IsRequired = request.IsRequired,
            // Wave 2 Step 2.1 Task 10 (L1, carried forward from Task 9's review): this
            // persistence decision is a SEPARATE concern from the validation gate above
            // (already registry-driven since Task 9) -- both used to independently
            // hardcode `== CustomFieldValueType.Select`, which could silently diverge for
            // a future non-boolean options-owning type. Now both share the same
            // registry-driven SelectOptionsOwnership.OwnsOptions check.
            Options = _registry.OwnsOptions(request.ValueType) ? request.Options : null,
            // R4: coerce "" -> null server-side before persistence (Oracle already
            // coerces "" to NULL on write -- IsNullOrWhiteSpace above in the gate,
            // and this normalization, keep the invariant true identically on all
            // three providers instead of only holding on two of them).
            ValidatorKind = request.ValidatorKind,
            ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam) ? null : request.ValidatorParam,
            SortOrder = request.SortOrder,
            IsActive = true,
            // The bundle builder copies this into FieldVersion.PublishedAtUtc below, and it
            // must read a real timestamp: HandleAuditableEntities (BaseDbContext) only stamps
            // CreatedAt for EntityState.Added entities inside SaveChangesAsync, which runs
            // after Build() below would otherwise have already read the CLR default
            // (DateTime.MinValue). HandleAuditableEntities still overwrites this with a fresh
            // DateTime.UtcNow at save time regardless, so the persisted CustomField.CreatedAt
            // ends up a few microseconds later than the value FieldVersion.PublishedAtUtc
            // captured -- that skew is harmless.
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(entity, ct);

        // D13: every new CustomField immediately gets its blueprint-shape
        // twin, committed in the SAME SaveChangesAsync call below -- never
        // a separate scope/transaction (Global Constraint C4). Without
        // this, EntityFieldValue's non-nullable FieldDefinitionId/
        // FieldVersionId FKs would have no target for any field created
        // after Step 1.3 ships, and Step 1.3's own dual-write exists
        // precisely to prevent that gap from ever opening.
        var bundle = _bundleBuilder.Build(entity);
        await _fieldDefinitions.AddAsync(bundle.Definition, ct);
        await _fieldVersions.AddAsync(bundle.Version, ct);
        foreach (var option in bundle.Options)
        {
            await _fieldOptions.AddAsync(option, ct);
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
            // The KeyExistsAsync pre-check above is TOCTOU-vulnerable: two concurrent
            // Creates for the same (tenant, entityType, key) can both pass it, then race
            // on SaveChangesAsync. The loser hits the DB-level unique index
            // (CustomFieldConfiguration.cs) instead of the pre-check, so it must be
            // caught here too -- same pattern as CreateTenantCommandHandler.cs.
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        return _idEncryption.Encrypt(entity.Id);
    }
}
