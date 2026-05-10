using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


/// <summary>Handler for GetEditionsQuery.</summary>
public sealed class GetEditionsQueryHandler
    : IQueryHandler<GetEditionsQuery, PagedResult<EditionListResponse>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;

    public GetEditionsQueryHandler(
        IEditionRepository editionRepo,
        IMapper mapper,
        ICurrentUser currentUser
    )
    {
        _editionRepo = editionRepo;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<EditionListResponse>>> Handle(
        GetEditionsQuery request,
        CancellationToken ct
    )
    {
        // Determine tenant scoping for edition visibility:
        // 1. If the query explicitly provides VisibleToTenantId, use it (e.g., creating child for specific parent)
        // 2. Else if the caller is a tenant admin or super admin in tenant context, scope to their effective tenant
        // 3. Else (super admin, no context) → show system editions only (visibleToTenantId = null)
        var visibleToTenantId =
            request.VisibleToTenantId
            ?? (
                _currentUser.IsSystemProtectedAdmin && _currentUser.ContextTenantId == null
                    ? null
                    : _currentUser.EffectiveTenantId
            );

        // When viewing in any tenant context (drill-down or tenant admin),
        // show ONLY that tenant's editions — exclude system editions.
        // Super admin without context sees system editions only.
        var excludeSystemEditions = visibleToTenantId.HasValue;

        var (items, totalCount) = await _editionRepo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IncludeRetired,
            visibleToTenantId,
            excludeSystemEditions,
            ct
        );

        var mapped = _mapper.Map<List<EditionListResponse>>(items);

        return new PagedResult<EditionListResponse>(
            mapped,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
