using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateCustomFieldCommand"/>. Updates display/behaviour
/// metadata only — the entity-type key and machine key are immutable after
/// creation to keep already-stored values addressable.
/// </summary>
public sealed class UpdateCustomFieldCommandHandler : IRequestHandler<UpdateCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateCustomFieldCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]);
        }
        var id = decrypted.Value;

        // GetByIdAsync runs under the tenant global filter, so another tenant's PRIVATE
        // id resolves to null. But the filter also admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin could still resolve a shared
        // global definition by id.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Ownership guard: a tenant principal must only mutate its OWN tenant's rows —
        // never a shared global (TenantId=null) or another tenant's field. Treat as
        // NotFound to avoid leaking existence. System principals (no TenantId) may
        // manage global definitions.
        if (_currentUser.TenantId.HasValue && entity.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Select fields must keep their options; non-Select fields must not carry any.
        var hasOptions = !string.IsNullOrWhiteSpace(request.Options);
        if (entity.ValueType == CustomFieldValueType.Select && !hasOptions)
        {
            return Error.Validation(ErrorCodes.Required, _l["customFields.optionsRequired"]);
        }
        if (entity.ValueType != CustomFieldValueType.Select && hasOptions)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.optionsNotAllowed"]);
        }

        entity.LabelEn = request.LabelEn;
        entity.LabelAr = request.LabelAr;
        entity.PlaceholderEn = request.PlaceholderEn;
        entity.PlaceholderAr = request.PlaceholderAr;
        entity.IsRequired = request.IsRequired;
        entity.Options = entity.ValueType == CustomFieldValueType.Select ? request.Options : null;
        entity.SortOrder = request.SortOrder;
        entity.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
