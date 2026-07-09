using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Commands;

public record DeleteApiKeyCommand(Guid KeyId, Guid TenantId) : ICommand;

public sealed class DeleteApiKeyCommandHandler : IRequestHandler<DeleteApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _apiKeyRepository;
    private readonly IRepository<ApiKeyUsageLog, Guid> _usageLogRepository;
    private readonly IRepository<ApiKeyDailyStats, Guid> _dailyStatsRepository;
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeChangeLogRepository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;

    public DeleteApiKeyCommandHandler(
        IRepository<ApiKey, Guid> apiKeyRepository,
        IRepository<ApiKeyUsageLog, Guid> usageLogRepository,
        IRepository<ApiKeyDailyStats, Guid> dailyStatsRepository,
        IRepository<ApiKeyScopeChangeLog, Guid> scopeChangeLogRepository,
        IIntegrationsUnitOfWork unitOfWork
    )
    {
        _apiKeyRepository = apiKeyRepository;
        _usageLogRepository = usageLogRepository;
        _dailyStatsRepository = dailyStatsRepository;
        _scopeChangeLogRepository = scopeChangeLogRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteApiKeyCommand request, CancellationToken ct)
    {
        var key = await _apiKeyRepository.GetByIdAsync(request.KeyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("API key not found."));

        // Fetch and delete associated telemetry records using Repository patterns for mockability in tests
        var logs = await _usageLogRepository
            .AsQueryable()
            .Where(l => l.ApiKeyId == request.KeyId)
            .ToListAsync(ct);
        _usageLogRepository.DeleteRange(logs);

        var stats = await _dailyStatsRepository
            .AsQueryable()
            .Where(s => s.ApiKeyId == request.KeyId)
            .ToListAsync(ct);
        _dailyStatsRepository.DeleteRange(stats);

        var scopeChanges = await _scopeChangeLogRepository
            .AsQueryable()
            .Where(s => s.ApiKeyId == request.KeyId)
            .ToListAsync(ct);
        _scopeChangeLogRepository.DeleteRange(scopeChanges);

        // Hard-delete the key itself via write repository
        _apiKeyRepository.Delete(key);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
