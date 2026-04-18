using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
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

/// <summary>Handler for GetEditionByIdQuery.</summary>
public sealed class GetEditionByIdQueryHandler : IQueryHandler<GetEditionByIdQuery, EditionResponse>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetEditionByIdQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<EditionResponse>> Handle(
        GetEditionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAsync(id, ct);
        if (edition == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        return _mapper.Map<EditionResponse>(edition);
    }
}
