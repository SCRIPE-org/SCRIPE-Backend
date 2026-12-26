using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetContactRolesQuery
/// </summary>
public sealed class GetContactRolesQueryHandler
    : IRequestHandler<GetContactRolesQuery, Result<PagedResult<ContactRoleListResponse>>>
{
    private readonly IContactRoleRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetContactRolesQueryHandler(IContactRoleRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<ContactRoleListResponse>>> Handle(
        GetContactRolesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = request.ContactId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.ContactId,
                ct
            )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<ContactRoleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
