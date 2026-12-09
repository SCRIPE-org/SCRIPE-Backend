using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Handler for <see cref="DeleteWorkItemCommand"/> (soft delete).
/// </summary>
public sealed class DeleteWorkItemCommandHandler : IRequestHandler<DeleteWorkItemCommand, Result>
{
    private readonly IWorkItemRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IWorkManagementUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IEntityReadAuthorizer? _ownerAuthorizer;

    public DeleteWorkItemCommandHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        IWorkManagementUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IEntityReadAuthorizer? ownerAuthorizer = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _ownerAuthorizer = ownerAuthorizer;
    }

    public async Task<Result> Handle(DeleteWorkItemCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("workItem") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("workItem"));
        }

        // Ownership & "own" data-scope guard: the global tenant filter admits system-level
        // (TenantId=null) rows to every tenant, so a tenant-scoped admin can resolve a
        // shared/global task by id. A tenant principal must only mutate its OWN tenant's rows,
        // and when work-items.delete is scoped to "own", must be creator or assignee.
        // Treat as NotFound to avoid leaking existence.
        if (
            !WorkItemAccessGuard.CanAccessTenant(
                _currentUser.TenantId,
                _currentUser.IsSuperAdmin,
                entity
            )
            || !WorkItemAccessGuard.CanAccessOwnScope(_currentUser, "work-items.delete", entity)
            || !await WorkItemAccessGuard.CanAccessOwnerAsync(_ownerAuthorizer, entity, ct)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("workItem"));
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
