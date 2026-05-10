using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.IdentityProvider;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Handler for GetIdentityProvidersQuery — paginated list.
/// </summary>
public sealed class GetIdentityProvidersQueryHandler
    : IQueryHandler<GetIdentityProvidersQuery, PagedResult<IdentityProviderListResponse>>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetIdentityProvidersQueryHandler(
        IIdentityProviderRepository repository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<IdentityProviderListResponse>>> Handle(
        GetIdentityProvidersQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            ct
        );

        var responses = items
            .Select(p => new IdentityProviderListResponse(
                Id: _idEncryption.Encrypt(p.Id),
                Name: p.Name,
                Slug: p.Slug,
                Protocol: p.Protocol,
                EnabledForAdmins: p.EnabledForAdmins,
                EnabledForUsers: p.EnabledForUsers,
                IsActive: p.IsActive,
                DisplayOrder: p.DisplayOrder,
                IconUrl: p.IconUrl,
                ButtonColor: p.ButtonColor,
                CreatedAt: p.CreatedAt
            ))
            .ToList();

        return new PagedResult<IdentityProviderListResponse>(
            responses,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
