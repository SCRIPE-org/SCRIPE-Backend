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
/// Represents the CreateApiKeyCommand type.
/// </summary>
public record CreateApiKeyCommand(
    Guid TenantId,
    string Name,
    string Scopes,
    int? ExpiryDays,
    string? Description = null,
    int? RateLimitPerMinute = null,
    int? MonthlyQuota = null,
    string? IpWhitelist = null
) : ICommand<CreateApiKeyResult>, IRequireFeature, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the CreateApiKeyResult type.
/// </summary>
public record CreateApiKeyResult(string PlainTextKey, string Id)
{
    // Keep the one-time response serializable without exposing it in formatted messages.
    public sealed override string ToString() => nameof(CreateApiKeyResult) + " [REDACTED]";
}

/// <summary>
/// Represents the CreateApiKeyCommandHandler type.
/// </summary>
public sealed class CreateApiKeyCommandHandler
    : IRequestHandler<CreateApiKeyCommand, Result<CreateApiKeyResult>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;

    public CreateApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
    }

    public async Task<Result<CreateApiKeyResult>> Handle(
        CreateApiKeyCommand request,
        CancellationToken ct
    )
    {
        // 0. Quota check
        var maxApiKeys = await _featureChecker.GetLimitAsync(
            request.TenantId,
            "Integrations.ApiKeys.MaxPerTenant",
            ct
        );
        if (maxApiKeys >= 0) // -1 = unlimited
        {
            var currentCount = await _repository.CountAsync(
                key => key.TenantId == request.TenantId,
                ct
            );
            if (currentCount >= maxApiKeys)
            {
                return Result.Failure<CreateApiKeyResult>(
                    Error.Validation(
                        "ApiKey.QuotaExceeded",
                        $"Maximum API keys limit reached ({maxApiKeys})."
                    )
                );
            }
        }

        // 1. Generate secure random bytes
        var randomBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(randomBytes);
        }

        var secretPart = Convert
            .ToBase64String(randomBytes)
            .Replace("+", "")
            .Replace("/", "")
            .Replace("=", "")
            .Substring(0, 32);

        // Plain text: sc_live_[secret]
        var plainTextKey = $"sc_live_{secretPart}";
        var prefix = secretPart.Substring(0, 8);

        // 2. Hash the key securely using SHA256
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(plainTextKey));
        var keyHash = Convert.ToBase64String(hashedBytes);

        var expiresAt = request.ExpiryDays.HasValue
            ? DateTime.UtcNow.AddDays(request.ExpiryDays.Value)
            : (DateTime?)null;

        var apiKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Prefix = prefix,
            KeyHash = keyHash,
            Scopes = request.Scopes,
            ExpiresAt = expiresAt,
            TenantId = request.TenantId,
            CreatedAt = DateTime.UtcNow,
            Description = request.Description ?? string.Empty,
            RateLimitPerMinute = request.RateLimitPerMinute,
            MonthlyQuota = request.MonthlyQuota,
            IpWhitelist = request.IpWhitelist,
        };

        await _repository.AddAsync(apiKey, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CreateApiKeyResult>.Success(
            new CreateApiKeyResult(plainTextKey, _idEncryption.Encrypt(apiKey.Id))
        );
    }
}
