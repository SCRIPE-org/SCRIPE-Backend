using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Site;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Site;

/// <summary>
/// Get sites query with pagination
/// </summary>
public sealed record GetSitesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentSiteId = null
) : IQuery<PagedResult<SiteListResponse>>;

public sealed class GetSitesQueryHandler : IQueryHandler<GetSitesQuery, PagedResult<SiteListResponse>>
{
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetSitesQueryHandler(ISiteRepository siteRepository, IIdEncryptionService idEncryption)
    {
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<SiteListResponse>>> Handle(GetSitesQuery request, CancellationToken ct)
    {
        var sites = await _siteRepository.GetAllAsync(ct);
        var query = sites.AsQueryable();

        // Filter by parent
        if (!string.IsNullOrEmpty(request.ParentSiteId))
        {
            var parentId = _idEncryption.TryDecrypt(request.ParentSiteId);
            if (parentId.HasValue)
            {
                query = query.Where(s => s.ParentSiteId == parentId.Value);
            }
        }

        // Search
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            query = query.Where(s => 
                s.Name.ToLower().Contains(search) || 
                s.Code.ToLower().Contains(search));
        }

        var totalCount = query.Count();
        var items = query
            .OrderBy(s => s.HierarchyLevel)
            .ThenBy(s => s.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var dtos = items.Select(s => new SiteListResponse(
            Id: _idEncryption.Encrypt(s.Id),
            Name: s.Name,
            Code: s.Code,
            ParentSiteName: s.ParentSite?.Name,
            HierarchyLevel: s.HierarchyLevel,
            IsActive: s.IsActive
        )).ToList();

        return PagedResult<SiteListResponse>.Create(dtos, totalCount, request.Page, request.PageSize);
    }
}

/// <summary>
/// Get site hierarchy tree
/// </summary>
public sealed record GetSiteHierarchyQuery(string? RootSiteId = null) : IQuery<IReadOnlyList<SiteTreeNode>>;

public sealed class GetSiteHierarchyQueryHandler : IQueryHandler<GetSiteHierarchyQuery, IReadOnlyList<SiteTreeNode>>
{
    private readonly ISiteRepository _siteRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetSiteHierarchyQueryHandler(ISiteRepository siteRepository, IIdEncryptionService idEncryption)
    {
        _siteRepository = siteRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<SiteTreeNode>>> Handle(GetSiteHierarchyQuery request, CancellationToken ct)
    {
        var allSites = await _siteRepository.GetAllAsync(ct);
        var siteList = allSites.Where(s => s.IsActive && !s.IsDeleted).ToList();

        Guid? rootId = null;
        if (!string.IsNullOrEmpty(request.RootSiteId))
        {
            rootId = _idEncryption.TryDecrypt(request.RootSiteId);
        }

        var rootSites = rootId.HasValue
            ? siteList.Where(s => s.Id == rootId.Value)
            : siteList.Where(s => s.ParentSiteId == null);

        return rootSites.Select(s => BuildTreeNode(s, siteList)).ToList();
    }

    private SiteTreeNode BuildTreeNode(Identity.Domain.Entities.Site site, List<Identity.Domain.Entities.Site> allSites)
    {
        var children = allSites
            .Where(s => s.ParentSiteId == site.Id)
            .Select(s => BuildTreeNode(s, allSites))
            .ToList();

        return new SiteTreeNode(
            Id: _idEncryption.Encrypt(site.Id),
            Name: site.Name,
            Code: site.Code,
            HierarchyLevel: site.HierarchyLevel,
            Children: children
        );
    }
}
