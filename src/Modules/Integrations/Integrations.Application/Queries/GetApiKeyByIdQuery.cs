using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Integrations.Application.DTOs;
using Integrations.Application.Services;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeyByIdQuery type.
/// </summary>
public record GetApiKeyByIdQuery(string KeyId, Guid TenantId)
    : IQuery<Result<ApiKeyDetailResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the GetApiKeyByIdQueryHandler type.
/// </summary>
public sealed class GetApiKeyByIdQueryHandler
    : IRequestHandler<GetApiKeyByIdQuery, Result<ApiKeyDetailResponse>>
{
    private readonly IApiKeyReadRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;
    private readonly IUserReader? _userReader;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetApiKeyByIdQueryHandler(
        IApiKeyReadRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IUserReader? userReader = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _localizer = localizer;
        _userReader = userReader;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<ApiKeyDetailResponse>> Handle(
        GetApiKeyByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<ApiKeyDetailResponse>(Error.NotFound(_localizer.NotFound("apiKey")));
        var keyId = decryptedKeyId.Value;

        var key = await _repository.GetByIdWithScopeChangesAsync(keyId, ct);

        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyDetailResponse>(Error.NotFound(_localizer.NotFound("apiKey")));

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

        var restrictedFields = await ApiKeyReadSecurityHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            ct
        );
        var owner = await ApiKeyReadSecurityHelper.ResolvePrincipalAsync(
            request.TenantId,
            key.OwnerUserId,
            _userReader,
            _idEncryption,
            restrictedFields,
            ct
        );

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
                scopeChanges,
                Environment: key.Environment,
                UseCase: key.UseCase,
                IconKey: key.IconKey,
                IconColor: key.IconColor,
                AllowedOrigins: key.AllowedOrigins,
                OwnerUserId: owner?.UserId,
                OwnerName: owner?.DisplayName,
                OwnerEmail: owner?.Email,
                OwnerInitials: owner?.Initials,
                NotifyOnExpiry: key.NotifyOnExpiry,
                NotifyOnUnusualActivity: key.NotifyOnUnusualActivity
            )
        );
    }
}
