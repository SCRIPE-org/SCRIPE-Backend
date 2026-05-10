using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.OAuthApplication;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Handler for GetOAuthApplicationsQuery — paginated list.
/// </summary>
public sealed class GetOAuthApplicationsQueryHandler
    : IQueryHandler<GetOAuthApplicationsQuery, PagedResult<OAuthApplicationListResponse>>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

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
