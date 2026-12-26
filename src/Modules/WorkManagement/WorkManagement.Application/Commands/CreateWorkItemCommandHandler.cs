using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using WorkManagement.Application.Abstractions;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Handler for <see cref="CreateWorkItemCommand"/>. Validates the optional
/// owning entity-type key against the cross-module type registry, then -- when
/// an id is also given -- that it's a real, existing row of that type via
/// <see cref="IEntityExistenceRegistry"/>. Stamps the current tenant.
/// </summary>
public sealed class CreateWorkItemCommandHandler
    : IRequestHandler<CreateWorkItemCommand, Result<string>>
{
    private readonly IWorkItemRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IWorkManagementUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _entityExistence;
    private readonly IUserReader _adminReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;

    public CreateWorkItemCommandHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        IWorkManagementUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry entityExistence,
        IUserReader adminReader,
        ICustomerAccountReader customerAccountReader,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _entityExistence = entityExistence;
        _adminReader = adminReader;
        _customerAccountReader = customerAccountReader;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateWorkItemCommand request, CancellationToken ct)
    {
        // P0: WorkItem has no documented "null = global/system row" design (unlike
        // CustomField). A no-tenant-context caller (e.g. a platform Super Admin who
        // hasn't drilled into a tenant) must be rejected outright -- otherwise the
        // entity below would be stamped TenantId = null, and BaseDbContext's global
        // tenant filter (TenantId == null OR TenantId == CurrentTenantId) would then
        // expose that row to every tenant, unconditionally.
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        Guid entityId = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            entityId = DeriveDeterministicId(tenantId.Value, request.IdempotencyKey.Trim());
            var existing = await _repository.GetByIdAsync(entityId, ct);
            if (existing is not null && existing.TenantId == tenantId.Value)
            {
                if (!MatchesPayload(existing, request) || existing.IsDeleted)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay(_idEncryption.Encrypt(existing.Id));
            }
        }

        // Quota-bypass edge case (WorkManagement.md §2, distinct from F-29 below):
        // keep the raw (possibly null) tenant separate from the feature-checker's
        // required non-nullable id. Using the substituted Guid.Empty for BOTH here
        // previously meant a no-tenant-context (system) principal's global-task
        // count was compared against "TenantId == Guid.Empty", which never matches
        // a real TenantId=null row -- so the quota silently never triggered for
        // global-task creation. Comparing against the real nullable tenantId (EF
        // translates `== null` to `IS NULL`) makes the count reflect reality too.
        // (tenantId is now guaranteed non-null by the guard above -- the no-tenant
        // "global task" scenario this comment describes can no longer reach here.)
        var featureTenantId = tenantId ?? Guid.Empty;
        var maxTasks = await _featureChecker.GetLimitAsync(
            featureTenantId,
            "WorkManagement.Tasks.MaxPerTenant",
            ct
        );
        if (maxTasks >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxTasks)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum tasks limit reached ({maxTasks})."
                );
            }
        }
        // If the task is attached to a host entity, its owning entity-type key must
        // be a registered, valid cross-module key.
        if (!string.IsNullOrWhiteSpace(request.OwnerEntityTypeKey))
        {
            if (!_entityTypes.IsRegistered(request.OwnerEntityTypeKey))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["workManagement.unknownEntityType", new { key = request.OwnerEntityTypeKey }]
                );
            }

            // The key is a known type -- now prove this specific id is a real row of
            // that type. Closes F-29's residual gap (see the removed comment this
            // replaces): IEntityTypeRegistry only proved the key was valid, never that
            // OwnerEntityId pointed at an actual, existing row.
            if (
                request.OwnerEntityId.HasValue
                && !await _entityExistence.ExistsAsync(
                    request.OwnerEntityTypeKey,
                    request.OwnerEntityId.Value,
                    _currentUser.EffectiveTenantId,
                    ct
                )
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l[
                        "workManagement.ownerEntityNotFound",
                        new { key = request.OwnerEntityTypeKey }
                    ]
                );
            }
        }

        // F-29: AssignedToId is documented as "an Identity actor id reference" without
        // distinguishing User vs. CustomerAccount, so both read-only cross-module adapters are
        // tried (Admin first, then User) before failing closed -- same shape as
        // CreateStaffMemberCommandHandler's IdentityUserId check (Hrms) and
        // CreatePartyCommandHandler's LinkedAdminId/LinkedCustomerAccountId checks (PartyKernel,
        // F-18b). No tenant context (system-level creation) skips this check rather
        // than inventing new behavior for that edge case.
        if (request.AssignedToId.HasValue && _currentUser.TenantId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(
                _currentUser.TenantId.Value,
                request.AssignedToId.Value,
                ct
            );
            if (adminResult.IsFailure)
            {
                var userResult = await _customerAccountReader.GetByIdAsync(
                    _currentUser.TenantId.Value,
                    request.AssignedToId.Value,
                    ct
                );
                if (userResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("assignee"));
                }
            }
        }

        var isTerminal = request.Status is WorkItemStatus.Done or WorkItemStatus.Cancelled;

        var entity = new Entity
        {
            Id = entityId,
            // tenantId is captured by the CountAsync predicate lambda above, which
            // makes the compiler's null-flow analysis lose track of the HasValue
            // guard at the top of this method (CS8629) -- ! is safe: we returned
            // early otherwise.
            TenantId = tenantId!.Value,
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
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception) when (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var raced = await _repository.GetByIdAsync(entityId, ct);
            if (raced is not null && !raced.IsDeleted && raced.TenantId == tenantId!.Value)
            {
                if (!MatchesPayload(raced, request))
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay(_idEncryption.Encrypt(raced.Id));
            }

            throw;
        }

        return _idEncryption.Encrypt(entity.Id);
    }

    private static Guid DeriveDeterministicId(Guid tenantId, string idempotencyKey)
    {
        var input = $"{tenantId:N}:work-items.create:{idempotencyKey}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static bool MatchesPayload(Entity existing, CreateWorkItemCommand request) =>
        string.Equals(existing.Title, request.Title, StringComparison.Ordinal)
        && string.Equals(existing.Description, request.Description, StringComparison.Ordinal)
        && existing.Status == request.Status
        && existing.Priority == request.Priority
        && existing.DueAt == request.DueAt
        && string.Equals(
            existing.OwnerEntityTypeKey,
            request.OwnerEntityTypeKey,
            StringComparison.Ordinal
        )
        && existing.OwnerEntityId == request.OwnerEntityId
        && existing.AssignedToId == request.AssignedToId;
}
