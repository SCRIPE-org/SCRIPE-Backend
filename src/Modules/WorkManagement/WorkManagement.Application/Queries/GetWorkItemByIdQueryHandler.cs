using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Mapping;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Queries;

/// <summary>
/// Handler for GetWorkItemByIdQuery
/// </summary>
public sealed class GetWorkItemByIdQueryHandler
    : IRequestHandler<GetWorkItemByIdQuery, Result<WorkItemResponse>>
{
    private readonly IWorkItemRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IEntityReadAuthorizer? _ownerAuthorizer;

    public GetWorkItemByIdQueryHandler(
        IWorkItemRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IEntityReadAuthorizer? ownerAuthorizer = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _ownerAuthorizer = ownerAuthorizer;
    }

    public async Task<Result<WorkItemResponse>> Handle(
        GetWorkItemByIdQuery request,
        CancellationToken ct
    )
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

        if (
            !WorkItemAccessGuard.CanAccessTenant(_currentUser, entity)
            || !WorkItemAccessGuard.CanAccessOwnScope(_currentUser, "work-items.view", entity)
            || !await WorkItemAccessGuard.CanAccessOwnerAsync(_ownerAuthorizer, entity, ct)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("workItem"));
        }

        return entity.ToResponse(_ids);
    }
}
