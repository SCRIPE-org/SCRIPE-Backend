using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for DeleteCustomFieldCommand
/// </summary>
public sealed class DeleteCustomFieldCommandHandler : IRequestHandler<DeleteCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DeleteCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteCustomFieldCommand request, CancellationToken ct)
    {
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

        // Ownership guard: the global tenant filter admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin can resolve a shared/global
        // definition by id. A tenant principal must only mutate its OWN tenant's rows —
        // never a shared global or another tenant's field. Treat as NotFound to avoid
        // leaking existence.
        if (_currentUser.TenantId.HasValue && entity.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        _repository.Delete(entity);

        // Wave 1 Step 1.4 (D20): soft-delete the FieldDefinition twin in the SAME
        // SaveChangesAsync call. A field created before Step 1.2's backfill (or before
        // Step 1.3's dual-write shipped) may have no twin yet -- skip silently, nothing
        // to propagate. Reused Id -- FieldDefinition.Id equals CustomField.Id (Step
        // 1.2's D2) -- so this is a direct lookup, no join. The module's soft-delete
        // cleanup job auto-discovers FieldDefinition via reflection already; marking it
        // deleted here is the only change needed for the existing cascade
        // (FieldVersion -> EntityFieldValue, both ON DELETE CASCADE) to purge the whole
        // twin automatically once the retention window passes.
        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is not null && !twin.IsDeleted)
        {
            _fieldDefinitions.Delete(twin);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}