using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeysQuery type.
/// </summary>
public record GetApiKeysQuery(Guid TenantId, int Page, int PageSize)
    : IQuery<Result<PagedResult<ApiKeyResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the GetApiKeysQueryHandler type.
/// </summary>
public sealed class GetApiKeysQueryHandler
    : IRequestHandler<GetApiKeysQuery, Result<PagedResult<ApiKeyResponse>>>
{
    private readonly IApiKeyReadRepository _repository;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeysQueryHandler(
        IApiKeyReadRepository repository,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<ApiKeyResponse>>> Handle(
        GetApiKeysQuery request,
        CancellationToken ct
    )
    {
        var (dbItems, total) = await _repository.GetPagedByTenantAsync(
            request.TenantId,
            request.Page,
            request.PageSize,
            ct
        );

        var items = dbItems
            .Select(x => new ApiKeyResponse(
                _idEncryption.Encrypt(x.Id),
                x.Name,
                x.Prefix,
                x.Scopes,
                x.ExpiresAt,
                x.RevokedAt,
                x.IsCurrentlyActive,
                x.CreatedAt
            ))
            .ToList();

        var result = new PagedResult<ApiKeyResponse>(items, total, request.Page, request.PageSize);
        return Result<PagedResult<ApiKeyResponse>>.Success(result);
    }
}
