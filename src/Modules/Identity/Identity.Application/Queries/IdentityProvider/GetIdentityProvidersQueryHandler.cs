using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.DTOs.IdentityProvider;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Handler for GetIdentityProvidersQuery — paginated list.
/// </summary>
public sealed class GetIdentityProvidersQueryHandler
    : IRequestHandler<GetIdentityProvidersQuery, Result<PagedResult<IdentityProviderListResponse>>>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetIdentityProvidersQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repository for querying OAuth/SAML application entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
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

    /// <summary>
    /// Handles <see cref="GetIdentityProvidersQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<IdentityProviderListResponse>>> Handle(
        GetIdentityProvidersQuery request,
        CancellationToken ct
    )
    {
        var (scopeAllowed, tenantId) = IdentityProviderScope.Resolve(
            _currentUser,
            request.TargetTenantId
        );
        if (!scopeAllowed)
        {
            return Result.Failure<PagedResult<IdentityProviderListResponse>>(
                Error.Forbidden(ErrorCodes.Forbidden, "Platform operator scope is required.")
            );
        }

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
                EnabledForOperationalUsers: p.EnabledForOperationalUsers,
                EnabledForCustomerAccounts: p.EnabledForCustomerAccounts,
                IsActive: p.IsActive,
                DisplayOrder: p.DisplayOrder,
                IconUrl: p.IconUrl,
                ButtonColor: p.ButtonColor,
                CreatedAt: p.CreatedAt,
                TrustIdpMfa: p.TrustIdpMfa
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
