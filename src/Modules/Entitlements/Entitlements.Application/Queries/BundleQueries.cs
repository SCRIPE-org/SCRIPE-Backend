using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get paginated list of bundles.</summary>
public sealed record GetBundlesPagedQuery(int Page, int PageSize, string? Search = null)
    : IQuery<PagedResult<BundleListResponse>>;

/// <summary>Get a single bundle by ID with all rules.</summary>
public sealed record GetBundleByIdQuery(string Id) : IQuery<BundleResponse>;
