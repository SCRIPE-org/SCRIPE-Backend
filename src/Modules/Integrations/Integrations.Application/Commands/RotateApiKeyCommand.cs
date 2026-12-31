using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

/// <summary>
/// Represents the RotateApiKeyCommand type.
/// </summary>
public record RotateApiKeyCommand(string KeyId, Guid TenantId)
    : ICommand<CreateApiKeyResult>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the RotateApiKeyCommandHandler type.
/// </summary>
public sealed class RotateApiKeyCommandHandler
    : IRequestHandler<RotateApiKeyCommand, Result<CreateApiKeyResult>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public RotateApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<CreateApiKeyResult>> Handle(
        RotateApiKeyCommand request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<CreateApiKeyResult>(Error.NotFound("API key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _repository.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<CreateApiKeyResult>(Error.NotFound("API key not found."));
        if (key.IsRevoked)
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("Cannot rotate a revoked API key.")
            );

        if (key.IsExpired)
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("Cannot rotate an expired API key.")
            );

        // Generate new secret
        var randomBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
            rng.GetBytes(randomBytes);

        var secretPart = Convert
            .ToBase64String(randomBytes)
            .Replace("+", "")
            .Replace("/", "")
            .Replace("=", "")
            .Substring(0, 32);

        var plainTextKey = $"{key.Environment.GetWirePrefix()}{secretPart}";
        var newPrefix = secretPart.Substring(0, 8);

        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(plainTextKey));
        var newKeyHash = Convert.ToBase64String(hashedBytes);

        // Update key — preserve all settings, reset usage tracking
        key.Prefix = newPrefix;
        key.KeyHash = newKeyHash;
        key.LastUsedAt = null;
        key.LastUsedFromIp = null;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CreateApiKeyResult>.Success(
            new CreateApiKeyResult(plainTextKey, _idEncryption.Encrypt(key.Id))
        );
    }
}
