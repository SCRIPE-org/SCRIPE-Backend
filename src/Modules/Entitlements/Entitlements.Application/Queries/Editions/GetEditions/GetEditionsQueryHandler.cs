using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Projections;
using Entitlements.Application.Queries.Editions.GetEditions;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Queries.Editions.GetEditions;

/// <summary>
/// Handler for GetEditionsQuery.
/// Uses AstraFlow projection to push SELECT to the database — no full entity materialization.
/// </summary>
public sealed class GetEditionsQueryHandler
    : IRequestHandler<GetEditionsQuery, Result<PagedResult<EditionListResponse>>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly EditionListProjection _projection;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionsQueryHandler(
        IEditionRepository editionRepo,
        EditionListProjection projection,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _editionRepo = editionRepo;
        _projection = projection;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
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

        // Build the base IQueryable using the repository's no-tracking queryable
        var query = _editionRepo
            .AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => request.IncludeRetired || !e.IsRetired)
            .Where(e => !excludeSystemEditions || !e.IsSystem)
            .Where(e => visibleToTenantId == null || e.Scope != EditionScope.Internal)
            .Where(e => visibleToTenantId == null || e.CreatedByTenantId == visibleToTenantId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = $"%{request.Search}%";
            query = query.Where(e =>
                EF.Functions.Like(e.Name, s)
                || EF.Functions.Like(e.DisplayNameEn, s)
                || (e.DisplayNameAr != null && EF.Functions.Like(e.DisplayNameAr, s))
            );
        }

        var totalCount = await query.CountAsync(ct);

        // Project to DTO at DB level — no entity materialization
        var items = await query
            .OrderBy(e => e.TierLevel)
            .ThenBy(e => e.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectWith(_projection)
            .ToListAsync(ct);

        // Encrypt IDs post-materialization (projections select raw GUIDs from database)
        var encryptedItems = items
            .Select(e =>
                e with
                {
                    Id = _idEncryption.Encrypt(Guid.Parse(e.Id)),
                    EditionCategoryId = !string.IsNullOrEmpty(e.EditionCategoryId)
                        ? _idEncryption.Encrypt(Guid.Parse(e.EditionCategoryId))
                        : null,
                }
            )
            .ToList();

        return new PagedResult<EditionListResponse>(
            encryptedItems,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
