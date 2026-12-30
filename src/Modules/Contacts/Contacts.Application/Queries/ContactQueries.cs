using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Contacts.Application.DTOs;

namespace Contacts.Application.Queries;

/// <summary>
/// Get contacts with pagination
/// </summary>
public sealed record GetContactsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Type = null,
    string? SortBy = null
) : IQuery<Result<PagedResult<ContactListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Get contact by ID — cached for 10 minutes
/// </summary>
public sealed record GetContactByIdQuery(Guid Id)
    : IQuery<Result<ContactResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"Contacts:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
