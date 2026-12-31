using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

/// <summary>
/// Command to update an API key configuration and metadata.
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
    string ChangedByUserName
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
public sealed class UpdateApiKeyCommandHandler : IRequestHandler<UpdateApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IRepository<ApiKeyScopeChangeLog, Guid> scopeLogRepo,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _scopeLogRepo = scopeLogRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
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

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
