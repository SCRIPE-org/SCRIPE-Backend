using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Application.Services;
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
    private readonly IUserReader? _userReader;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetApiKeysQueryHandler(
        IApiKeyReadRepository repository,
        IIdEncryptionService idEncryption,
        IUserReader? userReader = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _userReader = userReader;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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

        var restrictedFields = await ApiKeyReadSecurityHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            ct
        );
        var ownerCache = new Dictionary<Guid, ApiKeyPrincipalSummary?>();

        var items = new List<ApiKeyResponse>(dbItems.Count);
        foreach (var x in dbItems)
        {
            ApiKeyPrincipalSummary? owner = null;
            if (x.OwnerUserId is Guid ownerId && ownerId != Guid.Empty)
            {
                if (!ownerCache.TryGetValue(ownerId, out owner))
                {
                    owner = await ApiKeyReadSecurityHelper.ResolvePrincipalAsync(
                        request.TenantId,
                        ownerId,
                        _userReader,
                        _idEncryption,
                        restrictedFields,
                        ct
                    );
                    ownerCache[ownerId] = owner;
                }
            }

            items.Add(
                new ApiKeyResponse(
                    _idEncryption.Encrypt(x.Id),
                    x.Name,
                    x.Prefix,
                    x.Scopes,
                    x.ExpiresAt,
                    x.RevokedAt,
                    x.IsCurrentlyActive,
                    x.CreatedAt,
                    Description: x.Description,
                    LastUsedAt: x.LastUsedAt,
                    Environment: x.Environment,
                    UseCase: x.UseCase,
                    IconKey: x.IconKey,
                    IconColor: x.IconColor,
                    OwnerUserId: owner?.UserId,
                    OwnerName: owner?.DisplayName,
                    OwnerEmail: owner?.Email,
                    OwnerInitials: owner?.Initials
                )
            );
        }

        var result = new PagedResult<ApiKeyResponse>(items, total, request.Page, request.PageSize);
        return Result<PagedResult<ApiKeyResponse>>.Success(result);
    }
}
