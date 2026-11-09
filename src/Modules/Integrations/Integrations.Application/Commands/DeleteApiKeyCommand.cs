using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Commands;

/// <summary>
/// Command to delete an API key and associated logs, invalidating relevant API key caches.
/// </summary>
public record DeleteApiKeyCommand(string KeyId, Guid TenantId)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Enabled";

    /// <summary>
    /// Cache prefixes invalidated after successfully deleting an API key.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["ApiKey:"];
}

/// <summary>
/// Represents the DeleteApiKeyCommandHandler type.
/// </summary>
public sealed class DeleteApiKeyCommandHandler : IRequestHandler<DeleteApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _apiKeyRepository;
    private readonly IRepository<ApiKeyUsageLog, Guid> _usageLogRepository;
    private readonly IRepository<ApiKeyDailyStats, Guid> _dailyStatsRepository;
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeChangeLogRepository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteApiKeyCommandHandler(
        IRepository<ApiKey, Guid> apiKeyRepository,
        IRepository<ApiKeyUsageLog, Guid> usageLogRepository,
        IRepository<ApiKeyDailyStats, Guid> dailyStatsRepository,
        IRepository<ApiKeyScopeChangeLog, Guid> scopeChangeLogRepository,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _apiKeyRepository = apiKeyRepository;
        _usageLogRepository = usageLogRepository;
        _dailyStatsRepository = dailyStatsRepository;
        _scopeChangeLogRepository = scopeChangeLogRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteApiKeyCommand request, CancellationToken ct)
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure(Error.NotFound("API key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _apiKeyRepository.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("API key not found."));

        // Fetch and delete associated telemetry records using Repository patterns for mockability in tests
        var logs = await _usageLogRepository
            .AsQueryable()
            .Where(l => l.ApiKeyId == keyId)
            .ToListAsync(ct);
        _usageLogRepository.DeleteRange(logs);

        var stats = await _dailyStatsRepository
            .AsQueryable()
            .Where(s => s.ApiKeyId == keyId)
            .ToListAsync(ct);
        _dailyStatsRepository.DeleteRange(stats);

        var scopeChanges = await _scopeChangeLogRepository
            .AsQueryable()
            .Where(s => s.ApiKeyId == keyId)
            .ToListAsync(ct);
        _scopeChangeLogRepository.DeleteRange(scopeChanges);

        // Hard-delete the key itself via write repository
        _apiKeyRepository.Delete(key);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
