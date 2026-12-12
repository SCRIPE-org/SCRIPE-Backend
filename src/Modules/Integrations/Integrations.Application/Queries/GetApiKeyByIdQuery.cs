using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeyByIdQuery type.
/// </summary>
public record GetApiKeyByIdQuery(string KeyId, Guid TenantId)
    : IQuery<Result<ApiKeyDetailResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the GetApiKeyByIdQueryHandler type.
/// </summary>
public sealed class GetApiKeyByIdQueryHandler
    : IRequestHandler<GetApiKeyByIdQuery, Result<ApiKeyDetailResponse>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeyByIdQueryHandler(
        IRepository<ApiKey, Guid> repository,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<ApiKeyDetailResponse>> Handle(
        GetApiKeyByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<ApiKeyDetailResponse>(Error.NotFound("API key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _repository
            .AsQueryable()
            .Include(k => k.ScopeChangeLogs)
            .FirstOrDefaultAsync(k => k.Id == keyId, ct);

        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyDetailResponse>(Error.NotFound("API key not found."));

        var scopeChanges = key
            .ScopeChangeLogs.OrderByDescending(s => s.ChangedAt)
            .Take(5)
            .Select(s => new ApiKeyScopeChangeEntry(
                s.PreviousScopes,
                s.NewScopes,
                s.ChangedAt,
                s.ChangedByUserName
            ))
            .ToList();

        return Result<ApiKeyDetailResponse>.Success(
            new ApiKeyDetailResponse(
                _idEncryption.Encrypt(key.Id),
                key.Name,
                key.Description,
                key.Prefix,
                key.Scopes,
                key.ExpiresAt,
                key.RevokedAt,
                key.IsCurrentlyActive,
                key.CreatedAt,
                key.RateLimitPerMinute,
                key.BurstAllowancePercent,
                key.MonthlyQuota,
                key.QuotaResetDay,
                key.AlertThresholdPercent,
                key.TotalHits,
                key.TotalSuccessHits,
                key.TotalFailureHits,
                key.LastUsedAt,
                key.LastUsedFromIp,
                key.IpWhitelist,
                scopeChanges
            )
        );
    }
}
