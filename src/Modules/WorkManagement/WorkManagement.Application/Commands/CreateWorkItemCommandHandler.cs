using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using WorkManagement.Application.Abstractions;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Handler for <see cref="CreateWorkItemCommand"/>. Validates the optional
/// owning entity-type key against the cross-module registry and stamps the
/// current tenant.
/// </summary>
public sealed class CreateWorkItemCommandHandler : IRequestHandler<CreateWorkItemCommand, Result<string>>
{
    private readonly IWorkItemRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IWorkManagementUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;

    public CreateWorkItemCommandHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        IWorkManagementUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        IAdminReader adminReader,
        IUserReader userReader,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _adminReader = adminReader;
        _userReader = userReader;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateWorkItemCommand request, CancellationToken ct)
    {
        // Quota-bypass edge case (WorkManagement.md §2, distinct from F-29 below):
        // keep the raw (possibly null) tenant separate from the feature-checker's
        // required non-nullable id. Using the substituted Guid.Empty for BOTH here
        // previously meant a no-tenant-context (system) principal's global-task
        // count was compared against "TenantId == Guid.Empty", which never matches
        // a real TenantId=null row -- so the quota silently never triggered for
        // global-task creation. Comparing against the real nullable tenantId (EF
        // translates `== null` to `IS NULL`) makes the count reflect reality too.
        var tenantId = _currentUser.TenantId;
        var featureTenantId = tenantId ?? Guid.Empty;
        var maxTasks = await _featureChecker.GetLimitAsync(featureTenantId, "WorkManagement.Tasks.MaxPerTenant", ct);
        if (maxTasks >= 0)
        {
            var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxTasks)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum tasks limit reached ({maxTasks}).");
            }
        }
        // If the task is attached to a host entity, its owning entity-type key must
        // be a registered, valid cross-module key.
        if (!string.IsNullOrWhiteSpace(request.OwnerEntityTypeKey)
            && !_entityTypes.IsRegistered(request.OwnerEntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["workManagement.unknownEntityType", new { key = request.OwnerEntityTypeKey }]);
        }

        // F-29: AssignedToId is documented as "an Identity actor id reference" without
        // distinguishing Admin vs. User, so both read-only cross-module adapters are
        // tried (Admin first, then User) before failing closed -- same shape as
        // CreateStaffMemberCommandHandler's IdentityUserId check (Hrms) and
        // CreatePartyCommandHandler's LinkedAdminId/LinkedUserId checks (PartyKernel,
        // F-18b). No tenant context (system-level creation) skips this check rather
        // than inventing new behavior for that edge case.
        if (request.AssignedToId.HasValue && _currentUser.TenantId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(_currentUser.TenantId.Value, request.AssignedToId.Value, ct);
            if (adminResult.IsFailure)
            {
                var userResult = await _userReader.GetByIdAsync(_currentUser.TenantId.Value, request.AssignedToId.Value, ct);
                if (userResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("assignee"));
                }
            }
        }

        // F-29, residual/documented gap: unlike AssignedToId above, OwnerEntityId is NOT
        // existence/tenant-validated here. It is polymorphic across every type in the
        // cross-module Entity-Type Registry (IEntityTypeRegistry only proves the *key*
        // is a known type -- see the check above -- never that this specific id is a
        // real row of that type owned by the caller's tenant). Closing this fully would
        // need a new per-type existence-check reader registry (each owning module
        // registering a checker for its own key(s)), which does not exist anywhere in
        // this codebase today and would span every module that registers an entity
        // type -- a real architecture addition outside a single module's ownership
        // boundary, not a small fix. Tracked as the open half of F-29; do not treat this
        // comment's presence as "handled," and do not silently add a fake/no-op check
        // that would misrepresent this as closed.
        var isTerminal = request.Status is WorkItemStatus.Done or WorkItemStatus.Cancelled;

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            Title = request.Title,
            Description = request.Description,
            Status = request.Status,
            Priority = request.Priority,
            DueAt = request.DueAt,
            OwnerEntityTypeKey = request.OwnerEntityTypeKey,
            OwnerEntityId = request.OwnerEntityId,
            AssignedToId = request.AssignedToId,
            CompletedAt = isTerminal ? DateTime.UtcNow : null,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
