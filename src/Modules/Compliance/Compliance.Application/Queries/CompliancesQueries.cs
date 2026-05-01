using Core.Application.Common;
using Core.Application.Caching;
using Core.Application.Messaging;
using Compliance.Application.DTOs;

namespace Compliance.Application.Queries;

/// <summary>
      /// Get compliances with pagination
      /// </summary>
public sealed record GetCompliancesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IQuery<PagedResult<CompliancesListResponse>>;

      /// <summary>
            /// Get compliances by ID — cached for 10 minutes
            /// </summary>
      public sealed record GetCompliancesByIdQuery(string Id) : IQuery<CompliancesResponse>, ICacheable
            {
            public string CacheKey => $"Compliances:{Id}";
            public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
            }
