using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateWorkItemCommand"/>. Updates task detail only —
/// the owning entity binding is immutable after creation. Stamps CompletedAt
/// when the status transitions to a terminal state (Done/Cancelled) and clears
/// it when it moves back to an open state.
/// </summary>
public sealed class UpdateWorkItemCommandHandler : IRequestHandler<UpdateWorkItemCommand, Result>
{
    private readonly IWorkItemRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IWorkManagementUnitOfWork _unitOfWork;
    private readonly IUserReader _adminReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IEntityReadAuthorizer? _ownerAuthorizer;

    public UpdateWorkItemCommandHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        IWorkManagementUnitOfWork unitOfWork,
        IUserReader adminReader,
        ICustomerAccountReader customerAccountReader,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IEntityReadAuthorizer? ownerAuthorizer = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _customerAccountReader = customerAccountReader;
        _currentUser = currentUser;
        _l = localizer;
        _ownerAuthorizer = ownerAuthorizer;
    }

    public async Task<Result> Handle(UpdateWorkItemCommand request, CancellationToken ct)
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

        // GetByIdAsync runs under the tenant global filter, so another tenant's PRIVATE
        // id resolves to null. But the filter also admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin could still resolve a shared
        // global task by id.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("workItem"));
        }

        // Ownership & "own" data-scope guard: a tenant principal must only mutate its OWN
        // tenant's rows — never a shared global (TenantId=null) or another tenant's task.
        // When work-items.update is scoped to "own", the caller must be creator or assignee.
        // Treat as NotFound to avoid leaking existence. System principals (no TenantId) may
        // manage global tasks.
        if (
            !WorkItemAccessGuard.CanAccessTenant(
                _currentUser.TenantId,
                _currentUser.IsSuperAdmin,
                entity
            )
            || !WorkItemAccessGuard.CanAccessOwnScope(_currentUser, "work-items.update", entity)
            || !await WorkItemAccessGuard.CanAccessOwnerAsync(_ownerAuthorizer, entity, ct)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("workItem"));
        }

        // F-29: AssignedToId is documented as "an Identity actor id reference" without
        // distinguishing User vs. CustomerAccount, so both read-only cross-module adapters are
        // tried (Admin first, then User) before failing closed -- same shape as the
        // Create handler above and PartyKernel's UpdatePartyCommandHandler (F-18b).
        // Validated against the entity's OWN tenant (already confirmed to match the
        // caller above for tenant principals) rather than _currentUser.TenantId
        // directly, so a system principal updating a specific tenant's task still
        // validates against that task's real tenant instead of skipping the check.
        if (request.AssignedToId.HasValue && entity.TenantId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(
                entity.TenantId.Value,
                request.AssignedToId.Value,
                ct
            );
            if (adminResult.IsFailure)
            {
                var userResult = await _customerAccountReader.GetByIdAsync(
                    entity.TenantId.Value,
                    request.AssignedToId.Value,
                    ct
                );
                if (userResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("assignee"));
                }
            }
        }

        entity.Title = request.Title;
        entity.Description = request.Description;
        entity.Priority = request.Priority;
        entity.DueAt = request.DueAt;
        entity.AssignedToId = request.AssignedToId;
        entity.IsActive = request.IsActive;

        // Maintain CompletedAt as the status crosses the open/terminal boundary.
        var wasTerminal = entity.Status is WorkItemStatus.Done or WorkItemStatus.Cancelled;
        var isTerminal = request.Status is WorkItemStatus.Done or WorkItemStatus.Cancelled;
        entity.Status = request.Status;
        if (isTerminal && !wasTerminal)
        {
            entity.CompletedAt = DateTime.UtcNow;
        }
        else if (!isTerminal && wasTerminal)
        {
            entity.CompletedAt = null;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
