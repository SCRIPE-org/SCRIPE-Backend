using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="DeleteFieldGroupCommand"/> (soft delete).
///
/// Delete-behaviour decision (Wave 5 row 5.2, "four things to get right" #2): fields in
/// a deleted group are UNGROUPED, never blocked and never cascade-deleted --
/// FieldDefinitionConfiguration's own doc comment already commits to this ("a
/// deleted/missing group just leaves the field ungrouped, never blocks or cascades").
///
/// That configuration's OnDelete(DeleteBehavior.SetNull) is a database-level ON DELETE
/// constraint action, which only fires for a real SQL DELETE. FieldGroup is
/// ISoftDeletable (via Entity&lt;TId&gt;) and this handler's own Delete() call issues an
/// UPDATE (IsDeleted=true), never a DELETE -- so the DB-level SetNull action does NOT
/// fire here, the same class of gap Wave 3.5's research found for ClientSetNull. Left
/// unhandled, every FieldDefinition that was in this group would keep silently pointing
/// at a now-invisible (soft-deleted) group forever.
///
/// This handler closes that gap explicitly: every non-deleted FieldDefinition currently
/// pointing at this group -- across every tenant it is visible to, since a
/// platform-owned (TenantId=null) group can be referenced by many tenants' definitions
/// -- has its FieldGroupId set to null in the SAME SaveChangesAsync call as the group's
/// own soft-delete (Global Constraint C4).
/// </summary>
public sealed class DeleteFieldGroupCommandHandler
    : IRequestHandler<DeleteFieldGroupCommand, Result>
{
    private readonly IFieldGroupRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public DeleteFieldGroupCommandHandler(
        IFieldGroupRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(DeleteFieldGroupCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
        }

        // Ownership guard -- same shape as Update's.
        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
        }

        using var rlsScope =
            entity.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.DeleteFieldGroup.UngroupMembers"
                )
                : null;

        var members = await _fieldDefinitions.GetByFieldGroupIdIgnoringTenantAsync(entity.Id, ct);
        foreach (var member in members)
        {
            member.FieldGroupId = null;
            _fieldDefinitions.Update(member);
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
