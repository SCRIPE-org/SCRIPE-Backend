using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="UpdateOptionSetCommand"/> (P-4). Display metadata only -- StableKey and
/// tenant scope are immutable after creation.
/// </summary>
public sealed class UpdateOptionSetCommandHandler : IRequestHandler<UpdateOptionSetCommand, Result>
{
    private readonly IOptionSetRepository _sets;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateOptionSetCommandHandler(
        IOptionSetRepository sets,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _sets = sets;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateOptionSetCommand request, CancellationToken ct)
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

        // Ownership guard: a tenant principal mutates its OWN sets only -- never a shared platform
        // set and never another tenant's. NotFound rather than Forbidden so existence is not leaked,
        // the exact shape UpdateFieldGroupCommandHandler uses.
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

        // IsSystemManaged: no caller edits a platform-maintained set through this API, Super Admin
        // included. Placed AFTER the ownership guard so a tenant probing another tenant's set still
        // gets NotFound rather than a Forbidden that would confirm it exists.
        if (set.IsSystemManaged)
        {
            return OptionSetRefusals.SystemManaged(set, _l);
        }

        set.LabelEn = request.LabelEn;
        set.LabelAr = request.LabelAr;
        set.Description = request.Description;
        // Rotated safely: the entity was read TRACKED, so EF still holds the loaded value as the
        // concurrency check's original. Rotating a DETACHED entity's token would put the new value on
        // both sides of the comparison and defeat it.
        set.ConcurrencyStamp = Guid.NewGuid();

        _sets.Update(set);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
