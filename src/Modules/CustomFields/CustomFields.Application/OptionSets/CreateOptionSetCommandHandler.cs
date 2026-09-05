using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="CreateOptionSetCommand"/> (P-4). Same shape as
/// <c>CreateFieldGroupCommandHandler</c>: re-check the client-supplied global override server-side,
/// then guard the stable key at the application level because the database cannot.
/// </summary>
public sealed class CreateOptionSetCommandHandler
    : IRequestHandler<CreateOptionSetCommand, Result<string>>
{
    private readonly IOptionSetRepository _sets;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateOptionSetCommandHandler(
        IOptionSetRepository sets,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _sets = sets;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateOptionSetCommand request, CancellationToken ct)
    {
        var stableKey = request.StableKey?.Trim() ?? string.Empty;
        if (stableKey.Length == 0)
        {
            return Error.Validation(ErrorCodes.Required, _l.Required("stableKey"));
        }

        // IsGlobal is a client-supplied override -- re-check server-side authority before honouring
        // it, the exact guard CreateFieldGroupCommandHandler uses. A tenant-scoped caller sending
        // IsGlobal=true is either a stale UI or a deliberate attempt to publish a set into every
        // other tenant.
        if (request.IsGlobal && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.optionSets.globalRequiresSuperAdmin"]);
        }

        // THE APPLICATION-LEVEL GUARD, and for a platform-owned set it is the ONLY enforcement that
        // exists. TenantId is nullable, so the unique index on (TenantId, StableKey) is auto-filtered
        // to "TenantId IS NOT NULL" on SqlServer and Oracle and NULL-distinct on PostgreSql: two
        // platform sets could otherwise share a key on every provider without the database
        // objecting, and a schema export would then hold two rows claiming the same portable
        // identity. This is not belt-and-braces.
        if (await _sets.StableKeyExistsAsync(stableKey, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.Unique,
                _l["customFields.optionSets.stableKeyExists", new { key = stableKey }]);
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
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.scope.required"]);
        }

        var entity = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId,
            StableKey = stableKey,
            LabelEn = request.LabelEn,
            LabelAr = request.LabelAr,
            Description = request.Description,
            // Never from the request. The flag means "uneditable through this API by anyone", so a
            // caller able to set it could mint a set nobody can subsequently fix. Seed data only.
            IsSystemManaged = false,
            ConcurrencyStamp = Guid.NewGuid(),
            // No explicit CreatedAt: BaseDbContext.HandleAuditableEntities always overwrites it on
            // EntityState.Added, and nothing here reads the value before the save.
        };

        await _sets.AddAsync(entity, ct);
        await _uow.SaveChangesAsync(ct);

        return _enc.Encrypt(entity.Id);
    }
}
