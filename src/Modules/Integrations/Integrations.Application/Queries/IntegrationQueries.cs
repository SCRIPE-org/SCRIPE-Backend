using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Integrations.Application.DTOs;

namespace Integrations.Application.Queries;

/// <summary>
/// Get integrations with pagination
/// </summary>
public sealed record GetIntegrationsQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<IntegrationListResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Get integration by ID — cached for 10 minutes
/// </summary>
public sealed record GetIntegrationByIdQuery(string Id)
    : IQuery<Result<IntegrationResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"Integrations:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}
