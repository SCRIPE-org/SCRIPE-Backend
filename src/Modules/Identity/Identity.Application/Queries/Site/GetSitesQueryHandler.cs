using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Site;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Site;

public sealed class GetSitesQueryHandler
    : IQueryHandler<GetSitesQuery, PagedResult<SiteListResponse>>
{
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetSitesQueryHandler(ISiteRepository siteRepository, IIdEncryptionService idEncryption)
    {
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<SiteListResponse>>> Handle(
        GetSitesQuery request,
        CancellationToken ct
    )
    {
        var sites = await _siteRepository.GetAllAsync(ct);
        var query = sites.AsQueryable();

        if (!string.IsNullOrEmpty(request.ParentSiteId))
        {
            var parentId = _idEncryption.TryDecrypt(request.ParentSiteId);
            if (parentId.HasValue)
            {
                query = query.Where(s => s.ParentSiteId == parentId.Value);
            }
        }

        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            query = query.Where(s =>
                s.Name.ToLower().Contains(search) || s.Code.ToLower().Contains(search)
            );
        }

        var totalCount = query.Count();
        var items = query
            .OrderBy(s => s.HierarchyLevel)
            .ThenBy(s => s.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var dtos = items
            .Select(s => new SiteListResponse(
                Id: _idEncryption.Encrypt(s.Id),
                Name: s.Name,
                Code: s.Code,
                ParentSiteName: s.ParentSite?.Name,
                HierarchyLevel: s.HierarchyLevel,
                IsActive: s.IsActive
            ))
            .ToList();

        return new PagedResult<SiteListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}
