using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetContactPointByIdQuery
/// </summary>
public sealed class GetContactPointByIdQueryHandler
    : IRequestHandler<GetContactPointByIdQuery, Result<ContactPointResponse>>
{
    private readonly IContactPointRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetContactPointByIdQueryHandler(
        IContactPointRepository repository,
        SecureIdMapper ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _repository = repository;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<ContactPointResponse>> Handle(
        GetContactPointByIdQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var entity = await _repository.GetByIdReadOnlyAsync(request.Id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactPoint"));
        }

        var response = entity.ToResponse(_ids);
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "contact-points",
            ct
        );
        return restrictedFields.Contains(nameof(ContactPoint.Value))
            ? response with
            {
                Value = null,
            }
            : response;
    }
}
