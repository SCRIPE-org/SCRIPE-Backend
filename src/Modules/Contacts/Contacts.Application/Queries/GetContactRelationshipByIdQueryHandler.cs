using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetContactRelationshipByIdQuery
/// </summary>
public sealed class GetContactRelationshipByIdQueryHandler
    : IRequestHandler<GetContactRelationshipByIdQuery, Result<ContactRelationshipResponse>>
{
    private readonly IContactRelationshipRepository _repository;
    private readonly ICurrentUser _currentUser;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;

    public GetContactRelationshipByIdQueryHandler(
        IContactRelationshipRepository repository,
        ICurrentUser currentUser,
        SecureIdMapper ids,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<ContactRelationshipResponse>> Handle(
        GetContactRelationshipByIdQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contactRelationship") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactRelationship"));
        }

        return entity.ToResponse(_ids);
    }
}
