using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.OAuthApplication;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Handler for GetOAuthApplicationsQuery — paginated list.
/// </summary>
public sealed class GetOAuthApplicationsQueryHandler
    : IRequestHandler<GetOAuthApplicationsQuery, Result<PagedResult<OAuthApplicationListResponse>>>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOAuthApplicationsQueryHandler"/>.
    /// </summary>
    /// <param name="repository">Repository for querying OAuth/SAML application entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    public GetOAuthApplicationsQueryHandler(
        IOAuthApplicationRepository repository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetOAuthApplicationsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<OAuthApplicationListResponse>>> Handle(
        GetOAuthApplicationsQuery request,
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
            .Select(a => new OAuthApplicationListResponse(
                Id: _idEncryption.Encrypt(a.Id),
                DisplayName: a.DisplayName,
                Protocol: a.Protocol,
                ClientId: a.ClientId,
                ClientType: a.ClientType,
                AllowedScopes: a.AllowedScopes,
                AllowedGrantTypes: a.AllowedGrantTypes,
                IsActive: a.IsActive,
                RequirePkce: a.RequirePkce,
                LogoUri: a.LogoUri,
                Description: a.Description,
                CreatedAt: a.CreatedAt
            ))
            .ToList();

        return new PagedResult<OAuthApplicationListResponse>(
            responses,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
