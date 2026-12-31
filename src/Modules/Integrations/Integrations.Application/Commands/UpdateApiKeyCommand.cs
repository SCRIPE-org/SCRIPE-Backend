using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;

namespace Integrations.Application.Commands;

/// <summary>
/// Command to update an API key configuration and metadata.
/// <para><see cref="ApiKey.Environment"/> is intentionally omitted and immutable after creation.</para>
/// </summary>
public record UpdateApiKeyCommand(
    string KeyId,
    Guid TenantId,
    string? Name,
    string? Description,
    string? Scopes,
    int? RateLimitPerMinute,
    int? BurstAllowancePercent,
    int? MonthlyQuota,
    int? QuotaResetDay,
    int? AlertThresholdPercent,
    string? IpWhitelist,
    string ChangedByUserId,
    string ChangedByUserName,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? AllowedOrigins = null,
    string? OwnerUserId = null,
    bool? NotifyOnExpiry = null,
    bool? NotifyOnUnusualActivity = null,
    DateTime? ExpiresAt = null,
    [property: RestrictableFieldAlias("expiresAt")] bool ClearExpiration = false
) : ICommand, IRequireFeature, IHasRestrictableFields, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];

    /// <summary>
    /// Cache prefixes invalidated after updating an API key.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["ApiKey:"];

    /// <summary>
    /// FLS write-path enforcement primary resource key.
    /// </summary>
    public string RestrictableResource => "apikeys";

    /// <summary>
    /// Unions both <c>"apikeys"</c> and <c>"integrations"</c> FLS restriction sets to match
    /// <c>EndpointResourceResolver.ResolveAll</c> on <c>IntegrationsController</c> reads and
    /// the frontend <c>useApiKeyRestrictedFields</c> union. All four restriction candidates
    /// (<see cref="Name"/>, <see cref="Description"/>, <see cref="Scopes"/>,
    /// <see cref="IpWhitelist"/>) remain patch-safe via <c>!= null</c> guards.
    /// </summary>
    public IReadOnlyList<string> RestrictableResources => ["apikeys", "integrations"];
}

/// <summary>
/// Represents the UpdateApiKeyCommandHandler type.
/// </summary>
public sealed partial class UpdateApiKeyCommandHandler : IRequestHandler<UpdateApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUserReader? _userReader;
    private readonly IAuditService? _auditService;

    public UpdateApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IRepository<ApiKeyScopeChangeLog, Guid> scopeLogRepo,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IUserReader? userReader = null,
        IAuditService? auditService = null
    )
    {
        _repository = repository;
        _scopeLogRepo = scopeLogRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _userReader = userReader;
        _auditService = auditService;
    }

    public async Task<Result> Handle(UpdateApiKeyCommand request, CancellationToken ct)
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure(Error.NotFound("API key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _repository.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("API key not found."));
        if (key.IsRevoked)
            return Result.Failure(Error.Validation("Cannot update a revoked API key."));
        if (key.IsExpired)
            return Result.Failure(Error.Validation("Cannot update an expired API key."));

        var expiration = TryResolveExpiration(key, request.ExpiresAt, request.ClearExpiration);
        if (expiration.IsFailure)
            return Result.Failure(expiration.Error);
        var (expirationChanged, previousExpiresAt, targetExpiresAt) = expiration.Value;

        // Omission leaves the grant alone. Separator-only input represents an empty
        // grant, so repeating a clear must not create another history entry.
        var scopes = request.Scopes;
        if (scopes != null && scopes.All(c => c == ',' || char.IsWhiteSpace(c)))
            scopes = string.Empty;

        if (scopes != null && scopes != key.Scopes)
        {
            // An ordinary edit carries no renewed consent. Compare the whole request
            // before mutating any field, even when it also removes permissions.
            const StringSplitOptions options =
                StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;
            var granted = key.Scopes.Split(',', options).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var code in scopes.Split(',', options))
            {
                if (!granted.Contains(code))
                    return Result.Failure(Error.Forbidden());
            }

            var changeLog = new ApiKeyScopeChangeLog
            {
                Id = Guid.NewGuid(),
                ApiKeyId = key.Id,
                TenantId = key.TenantId,
                PreviousScopes = key.Scopes,
                NewScopes = scopes,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = request.ChangedByUserId,
                ChangedByUserName = request.ChangedByUserName,
            };
            await _scopeLogRepo.AddAsync(changeLog, ct);
            key.Scopes = scopes;
        }

        if (request.Name != null)
            key.Name = request.Name;
        if (request.Description != null)
            key.Description = request.Description;
        if (request.RateLimitPerMinute.HasValue)
            key.RateLimitPerMinute = request.RateLimitPerMinute;
        if (request.BurstAllowancePercent.HasValue)
            key.BurstAllowancePercent = request.BurstAllowancePercent;
        if (request.MonthlyQuota.HasValue)
            key.MonthlyQuota = request.MonthlyQuota;
        if (request.QuotaResetDay.HasValue)
            key.QuotaResetDay = Math.Clamp(request.QuotaResetDay.Value, 1, 28); // Safety clamp
        if (request.AlertThresholdPercent.HasValue)
            key.AlertThresholdPercent = Math.Clamp(request.AlertThresholdPercent.Value, 0, 100);
        if (request.IpWhitelist != null)
            key.IpWhitelist = request.IpWhitelist;

        if (request.UseCase != null)
        {
            var normalizedUseCase = ApiKeyMetadataAllowlist.NormalizeOptional(request.UseCase);
            if (!ApiKeyMetadataAllowlist.IsValidUseCase(normalizedUseCase))
                return Result.Failure(
                    Error.Validation("ApiKey.InvalidUseCase", "Unsupported API key use case.")
                );
            key.UseCase = normalizedUseCase;
        }

        if (request.IconKey != null)
        {
            var normalizedIconKey = ApiKeyMetadataAllowlist.NormalizeOptional(request.IconKey);
            if (!ApiKeyMetadataAllowlist.IsValidIconKey(normalizedIconKey))
                return Result.Failure(
                    Error.Validation("ApiKey.InvalidIconKey", "Unsupported API key icon key.")
                );
            key.IconKey = normalizedIconKey;
        }

        if (request.IconColor != null)
        {
            var normalizedIconColor = ApiKeyMetadataAllowlist.NormalizeOptional(request.IconColor);
            if (!ApiKeyMetadataAllowlist.IsValidIconColor(normalizedIconColor))
                return Result.Failure(
                    Error.Validation("ApiKey.InvalidIconColor", "Unsupported API key icon color.")
                );
            key.IconColor = normalizedIconColor;
        }

        if (request.AllowedOrigins != null)
        {
            if (
                !ApiKeyAllowedOrigins.TryNormalize(
                    request.AllowedOrigins,
                    key.Environment,
                    out var normalizedOrigins,
                    out var originsError
                )
            )
            {
                return Result.Failure(
                    Error.Validation(
                        "ApiKey.InvalidAllowedOrigins",
                        originsError ?? ApiKeyAllowedOrigins.InvalidMessage
                    )
                );
            }
            key.AllowedOrigins = normalizedOrigins;
        }

        Guid? previousOwnerId = key.OwnerUserId;
        var ownerChanged = false;
        if (request.OwnerUserId != null)
        {
            if (string.IsNullOrWhiteSpace(request.OwnerUserId))
            {
                ownerChanged = key.OwnerUserId.HasValue;
                key.OwnerUserId = null;
            }
            else
            {
                var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId.Trim());
                if (decryptedOwner is null || decryptedOwner == Guid.Empty || _userReader is null)
                {
                    return Result.Failure(
                        Error.Validation(
                            "ApiKey.InvalidOwner",
                            "Owner must be an active member of the current tenant."
                        )
                    );
                }

                if (decryptedOwner.Value != key.OwnerUserId)
                {
                    var ownerCheck = await _userReader.GetByIdAsync(
                        request.TenantId,
                        decryptedOwner.Value,
                        ct
                    );
                    if (!ownerCheck.IsSuccess)
                    {
                        return Result.Failure(
                            Error.Validation(
                                "ApiKey.InvalidOwner",
                                "Owner must be an active member of the current tenant."
                            )
                        );
                    }

                    key.OwnerUserId = decryptedOwner.Value;
                    ownerChanged = true;
                }
            }
        }

        if (request.NotifyOnExpiry.HasValue)
            key.NotifyOnExpiry = request.NotifyOnExpiry.Value;
        if (request.NotifyOnUnusualActivity.HasValue)
            key.NotifyOnUnusualActivity = request.NotifyOnUnusualActivity.Value;
        if (expirationChanged)
            key.ExpiresAt = targetExpiresAt;

        await _unitOfWork.SaveChangesAsync(ct);

        if (expirationChanged && _auditService is not null)
            await LogExpirationUpdatedAsync(key.Id, previousExpiresAt, key.ExpiresAt, ct);

        if (ownerChanged && _auditService is not null)
        {
            var prevEnc = previousOwnerId is { } prev
                ? _idEncryption.Encrypt(prev)
                : null;
            var nextEnc = key.OwnerUserId is { } next
                ? _idEncryption.Encrypt(next)
                : null;
            await _auditService.LogEntityChangeAsync(
                eventType: "ApiKey.OwnerTransferred",
                entityType: "ApiKey",
                entityId: key.Id.ToString("D"),
                oldValues: JsonSerializer.Serialize(new { ownerUserId = prevEnc }),
                newValues: JsonSerializer.Serialize(new { ownerUserId = nextEnc }),
                changedProperties: "OwnerUserId",
                ct: ct
            );
        }

        return Result.Success();
    }
}
