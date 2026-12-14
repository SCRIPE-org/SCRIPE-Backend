using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="DeleteOptionSetCommand"/> (P-4, soft delete).
///
/// <para>
/// <b>Refuses while any field version is still bound, in any tenant.</b> The count deliberately
/// ignores query filters: a platform-owned set is bound by other tenants' fields, and a
/// tenant-filtered count would return zero for a Super Admin -- whose ambient tenant is null -- so
/// the delete would proceed and leave every one of those tenants' fields pointing at a version that
/// no longer resolves.
/// </para>
///
/// <para>
/// Versions and items are left to the cascade both <c>OptionSetVersionConfiguration</c> and
/// <c>OptionSetItemConfiguration</c> declare. A soft delete issues an UPDATE, not a DELETE, so that
/// DB-level cascade does not fire here -- the children stay until the module's soft-delete cleanup
/// job purges the parent row, at which point they go with it. That is acceptable only because
/// nothing can be bound to them, which is exactly what the refusal above guarantees.
/// </para>
/// </summary>
public sealed class DeleteOptionSetCommandHandler : IRequestHandler<DeleteOptionSetCommand, Result>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public DeleteOptionSetCommandHandler(
        IOptionSetRepository sets,
        IOptionSetVersionRepository versions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _sets = sets;
        _versions = versions;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(DeleteOptionSetCommand request, CancellationToken ct)
    {
        var decrypted = _enc.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity(OptionSetRefusals.SetEntity) }]
            );
        }

        var set = await _sets.GetByIdAsync(decrypted.Value, ct);
        if (set is null || set.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        // Ownership guard -- same shape as Update's.
        if (_currentUser.TenantId.HasValue)
        {
            if (set.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSetRefusals.SetEntity)
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        if (set.IsSystemManaged)
        {
            return OptionSetRefusals.SystemManaged(set, _l);
        }

        using var rlsScope =
            set.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.DeleteOptionSet.CountBoundVersions"
                )
                : null;

        var boundFields = await _versions.CountBoundFieldVersionsIgnoringTenantAsync(set.Id, ct);
        if (boundFields > 0)
        {
            return Error.Conflict(
                ErrorCodes.HasDependentChildren,
                _l["customFields.optionSets.inUse", new { count = boundFields }]
            );
        }

        _sets.Delete(set);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
