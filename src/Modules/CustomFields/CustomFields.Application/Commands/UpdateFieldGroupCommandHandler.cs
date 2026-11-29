using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateFieldGroupCommand"/>. Updates display metadata only --
/// EntityTypeKey and tenant scope are immutable after creation, same convention as
/// UpdateCustomFieldCommandHandler.
/// </summary>
public sealed class UpdateFieldGroupCommandHandler
    : IRequestHandler<UpdateFieldGroupCommand, Result>
{
    private readonly IFieldGroupRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateFieldGroupCommandHandler(
        IFieldGroupRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateFieldGroupCommand request, CancellationToken ct)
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

        // Ownership guard: a tenant principal must only mutate its OWN tenant's groups --
        // never a shared platform group (TenantId=null) or another tenant's group. Treat
        // as NotFound to avoid leaking existence -- exact same shape as
        // UpdateCustomFieldCommandHandler's guard. This is what stops a tenant admin from
        // editing a platform-owned group.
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

        entity.LabelEn = request.LabelEn;
        entity.LabelAr = request.LabelAr;
        entity.SortOrder = request.SortOrder;
        entity.ConcurrencyStamp = Guid.NewGuid();

        _repository.Update(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
