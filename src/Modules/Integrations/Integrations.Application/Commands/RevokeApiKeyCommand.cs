using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

/// <summary>
/// Represents the RevokeApiKeyCommand type.
/// </summary>
public record RevokeApiKeyCommand(Guid TenantId, string KeyId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the RevokeApiKeyCommandHandler type.
/// </summary>
public sealed class RevokeApiKeyCommandHandler : IRequestHandler<RevokeApiKeyCommand, Result>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public RevokeApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(RevokeApiKeyCommand request, CancellationToken ct)
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure(Error.NotFound("API Key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _repository.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
        {
            return Result.Failure(Error.NotFound("API Key not found."));
        }

        if (key.RevokedAt.HasValue)
        {
            return Result.Failure(Error.Validation("API Key is already revoked."));
        }

        key.RevokedAt = DateTime.UtcNow;
        key.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
