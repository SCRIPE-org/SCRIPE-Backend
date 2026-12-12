using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeysQuery type.
/// </summary>
public record GetApiKeysQuery(Guid TenantId, int Page, int PageSize)
    : IQuery<Result<PagedResult<ApiKeyResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the GetApiKeysQueryHandler type.
/// </summary>
public sealed class GetApiKeysQueryHandler
    : IRequestHandler<GetApiKeysQuery, Result<PagedResult<ApiKeyResponse>>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeysQueryHandler(
        IRepository<ApiKey, Guid> repository,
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
        var query = _repository
            .AsQueryable()
            .AsNoTracking()
            .Where(x => x.TenantId == request.TenantId)
            .OrderByDescending(x => x.CreatedAt);

        var total = await query.CountAsync(ct);
        var dbItems = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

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
