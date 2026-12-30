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
/// Handler for GetContactRelationshipsQuery
/// </summary>
public sealed class GetContactRelationshipsQueryHandler
    : IRequestHandler<
        GetContactRelationshipsQuery,
        Result<PagedResult<ContactRelationshipListResponse>>
    >
{
    private readonly IContactRelationshipRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetContactRelationshipsQueryHandler(
        IContactRelationshipRepository repository,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<ContactRelationshipListResponse>>> Handle(
        GetContactRelationshipsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var (items, totalCount) = request.ContactId.HasValue
            ? await _repository.GetPagedAsync(
                tenantId.Value,
                request.Page,
                request.PageSize,
                request.Search,
                request.ContactId,
                ct
            )
            : await _repository.GetPagedAsync(
                tenantId.Value,
                request.Page,
                request.PageSize,
                request.Search,
                ct
            );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<ContactRelationshipListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
