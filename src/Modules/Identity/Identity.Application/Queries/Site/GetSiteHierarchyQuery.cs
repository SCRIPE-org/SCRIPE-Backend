using Core.Application.Messaging;
using Identity.Application.DTOs.Site;

namespace Identity.Application.Queries.Site;

/// <summary>
/// Get site hierarchy tree
/// </summary>
public sealed record GetSiteHierarchyQuery(string? RootSiteId = null) : IQuery<IReadOnlyList<SiteTreeNode>>;
