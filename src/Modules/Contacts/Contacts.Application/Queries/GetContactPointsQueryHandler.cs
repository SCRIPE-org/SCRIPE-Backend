using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetContactPointsQuery
/// </summary>
public sealed class GetContactPointsQueryHandler
    : IRequestHandler<GetContactPointsQuery, Result<PagedResult<ContactPointListResponse>>>
{
    private readonly IContactPointRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetContactPointsQueryHandler(
        IContactPointRepository repository,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<ContactPointListResponse>>> Handle(
        GetContactPointsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (
            request.Page < 1
            || request.PageSize is < 1 or > PagedResult<ContactPointListResponse>.MaxPageSize
            || (long)(request.Page - 1) > int.MaxValue / request.PageSize
            || request.Search?.Length > 300
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid contact point paging or search value."
            );
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "contact-points",
            ct
        );
        var valueRestricted = restrictedFields.Contains(nameof(ContactPoint.Value));
        if (valueRestricted && !string.IsNullOrWhiteSpace(request.Search))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Contact point search is unavailable because the contact value field is restricted."
            );
        }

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
        if (valueRestricted)
        {
            dtos = dtos.Select(item => item with { Value = null }).ToList();
        }

        return new PagedResult<ContactPointListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
