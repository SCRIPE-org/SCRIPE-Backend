using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Site;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Site;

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
