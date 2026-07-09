using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

public record GetApiKeyByIdQuery(Guid KeyId, Guid TenantId) : IQuery<Result<ApiKeyDetailResponse>>;

public sealed class GetApiKeyByIdQueryHandler : IRequestHandler<GetApiKeyByIdQuery, Result<ApiKeyDetailResponse>>
{
    private readonly IRepository<ApiKey, Guid> _repository;

    public GetApiKeyByIdQueryHandler(IRepository<ApiKey, Guid> repository)
        => _repository = repository;

    public async Task<Result<ApiKeyDetailResponse>> Handle(GetApiKeyByIdQuery request, CancellationToken ct)
    {
        var key = await _repository.AsQueryable()
            .Include(k => k.ScopeChangeLogs)
            .FirstOrDefaultAsync(k => k.Id == request.KeyId, ct);

        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyDetailResponse>(Error.NotFound("API key not found."));

        var scopeChanges = key.ScopeChangeLogs
            .OrderByDescending(s => s.ChangedAt)
            .Take(5)
            .Select(s => new ApiKeyScopeChangeEntry(
                s.PreviousScopes,
                s.NewScopes,
                s.ChangedAt,
                s.ChangedByUserName))
            .ToList();

        return Result<ApiKeyDetailResponse>.Success(new ApiKeyDetailResponse(
            key.Id, key.Name, key.Description, key.Prefix, key.Scopes,
            key.ExpiresAt, key.RevokedAt, key.IsActive, key.CreatedAt,
            key.RateLimitPerMinute, key.BurstAllowancePercent,
            key.MonthlyQuota, key.QuotaResetDay, key.AlertThresholdPercent,
            key.TotalHits, key.TotalSuccessHits, key.TotalFailureHits,
            key.LastUsedAt, key.LastUsedFromIp, key.IpWhitelist,
            scopeChanges));
    }
}
