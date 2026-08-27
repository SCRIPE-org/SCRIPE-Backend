using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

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
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Integrations.Enabled";
}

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
        IIdEncryptionService idEncryption)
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

        // Track scope changes
        if (request.Scopes != null && request.Scopes != key.Scopes)
        {
            var changeLog = new ApiKeyScopeChangeLog
            {
                Id = Guid.NewGuid(),
                ApiKeyId = key.Id,
                PreviousScopes = key.Scopes,
                NewScopes = request.Scopes,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = request.ChangedByUserId,
                ChangedByUserName = request.ChangedByUserName
            };
            await _scopeLogRepo.AddAsync(changeLog, ct);
            key.Scopes = request.Scopes;
        }

        if (request.Name != null) key.Name = request.Name;
        if (request.Description != null) key.Description = request.Description;
        if (request.RateLimitPerMinute.HasValue) key.RateLimitPerMinute = request.RateLimitPerMinute;
        if (request.BurstAllowancePercent.HasValue) key.BurstAllowancePercent = request.BurstAllowancePercent;
        if (request.MonthlyQuota.HasValue) key.MonthlyQuota = request.MonthlyQuota;
        if (request.QuotaResetDay.HasValue)
            key.QuotaResetDay = Math.Clamp(request.QuotaResetDay.Value, 1, 28); // Safety clamp
        if (request.AlertThresholdPercent.HasValue)
            key.AlertThresholdPercent = Math.Clamp(request.AlertThresholdPercent.Value, 0, 100);
        if (request.IpWhitelist != null) key.IpWhitelist = request.IpWhitelist;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
