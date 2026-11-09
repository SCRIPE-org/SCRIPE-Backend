using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

using Entity = CustomFields.Domain.Entities.FieldGroup;

/// <summary>
/// Handler for <see cref="CreateFieldGroupCommand"/>. FieldGroup's first write path
/// (Wave 5 row 5.2) -- validates the target entity-type key against the cross-module
/// registry and re-checks IsGlobal server-side, same shape as
/// CreateCustomFieldCommandHandler.
/// </summary>
public sealed class CreateFieldGroupCommandHandler
    : IRequestHandler<CreateFieldGroupCommand, Result<string>>
{
    private readonly IFieldGroupRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateFieldGroupCommandHandler(
        IFieldGroupRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateFieldGroupCommand request, CancellationToken ct)
    {
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]
            );
        }

        // IsGlobal is a client-supplied override -- re-check server-side authority before
        // honoring it, exact same guard CreateCustomFieldCommandHandler uses. A tenant-scoped
        // caller sending IsGlobal=true is either a stale UI or a deliberate attempt to leak a
        // group into every other tenant.
        if (request.IsGlobal && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.groups.globalRequiresSuperAdmin"]
            );
        }

        // Wave 6 row 6.5. The APPLICATION-LEVEL guard, and for platform-global groups it is the ONLY
        // one: TenantId is nullable, so the unique index on (TenantId, EntityTypeKey, StableKey) is
        // auto-filtered to non-null on SqlServer and Oracle and NULL-distinct on PostgreSql. Two
        // platform groups could otherwise share a key on every provider without the database
        // objecting -- and a schema export would then have two rows claiming the same identity.
        if (
            await _repository.StableKeyExistsAsync(
                request.EntityTypeKey,
                request.StableKey,
                null,
                ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.Unique,
                _l["customFields.groups.stableKeyExists", new { key = request.StableKey }]
            );
        }

        Guid? resolvedTenantId;
        if (request.IsGlobal)
        {
            resolvedTenantId = null;
        }
        else if (_currentUser.TenantId.HasValue)
        {
            resolvedTenantId = _currentUser.TenantId.Value;
        }
        else
        {
            return Error.Validation(ErrorCodes.ValidationFailed, _l["customFields.scope.required"]);
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId,
            EntityTypeKey = request.EntityTypeKey,
            StableKey = request.StableKey,
            LabelEn = request.LabelEn,
            LabelAr = request.LabelAr,
            SortOrder = request.SortOrder,
            ConcurrencyStamp = Guid.NewGuid(),
            // Fix round 1 (M-8): no explicit CreatedAt -- HandleAuditableEntities
            // (BaseDbContext) always overwrites it with a fresh DateTime.UtcNow on
            // EntityState.Added at SaveChangesAsync time. CreateCustomFieldCommandHandler
            // sets it explicitly for a real reason (FieldDefinitionBundleBuilder.Build reads
            // CustomField.CreatedAt BEFORE save, to stamp FieldVersion.PublishedAtUtc);
            // FieldGroup has no such pre-save reader, so there is nothing here that needs the
            // value before the interceptor stamps it anyway.
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
