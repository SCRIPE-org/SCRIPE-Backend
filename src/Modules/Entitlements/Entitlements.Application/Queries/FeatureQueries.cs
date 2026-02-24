using Core.Application.Common;
using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>
      /// Get features with pagination
      /// </summary>
public sealed record GetFeaturesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<PagedResult<FeatureListResponse>>;

      /// <summary>
            /// Get feature by ID — cached for 10 minutes
            /// </summary>
      public sealed record GetFeatureByIdQuery(string Id) : IQuery<FeatureResponse>, ICacheable
            {
            public string CacheKey => $"Features:{Id}";
            public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
            }
