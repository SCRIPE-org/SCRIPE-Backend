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
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;

    public CreateWorkItemCommandHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        IWorkManagementUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateWorkItemCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var maxTasks = await _featureChecker.GetLimitAsync(tenantId, "WorkManagement.Tasks.MaxPerTenant", ct);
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
