using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

public record GetApiKeysQuery(Guid TenantId, int Page, int PageSize) : IQuery<Result<PagedResult<ApiKeyResponse>>>;

public sealed class GetApiKeysQueryHandler : IRequestHandler<GetApiKeysQuery, Result<PagedResult<ApiKeyResponse>>>
{
    private readonly IRepository<ApiKey, Guid> _repository;

    public GetApiKeysQueryHandler(IRepository<ApiKey, Guid> repository)
    {
        _repository = repository;
    }

    public async Task<Result<PagedResult<ApiKeyResponse>>> Handle(GetApiKeysQuery request, CancellationToken ct)
    {
        var query = _repository.AsQueryable()
            .AsNoTracking()
            .Where(x => x.TenantId == request.TenantId)
            .OrderByDescending(x => x.CreatedAt);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ApiKeyResponse(
                x.Id,
                x.Name,
                x.Prefix,
                x.Scopes,
                x.ExpiresAt,
                x.RevokedAt,
                x.IsActive,
                x.CreatedAt
            ))
            .ToListAsync(ct);

        var result = new PagedResult<ApiKeyResponse>(items, total, request.Page, request.PageSize);
        return Result<PagedResult<ApiKeyResponse>>.Success(result);
    }
}
