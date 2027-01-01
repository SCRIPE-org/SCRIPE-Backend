using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;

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
    string? IpWhitelist = null,
    ApiKeyEnvironment Environment = ApiKeyEnvironment.Production,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? AllowedOrigins = null,
    string? OwnerUserId = null,
    bool NotifyOnExpiry = true,
    bool NotifyOnUnusualActivity = false
) : ICommand<CreateApiKeyResult>, IRequireFeature, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];

    internal const string InvalidExpiryMessage =
        "Expiry days must be positive and yield a valid UTC date.";

    internal static bool TryResolveExpiry(
        int? expiryDays,
        DateTime issuedAt,
        out DateTime? expiresAt
    )
    {
        expiresAt = null;
        if (expiryDays is not int days)
            return true;

        if (days <= 0 || days > (DateTime.MaxValue.Date - issuedAt.Date).Days)
            return false;

        expiresAt = issuedAt.AddDays(days);
        return true;
    }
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
    private readonly TenantCredentialUsage? _usage;
    private readonly IQuotaCounterService? _counters;
    private readonly IUserReader? _userReader;
    private readonly ICurrentUser? _currentUser;

    public CreateApiKeyCommandHandler(
        IRepository<ApiKey, Guid> repository,
        IIntegrationsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        TenantCredentialUsage? usage = null,
        IQuotaCounterService? counters = null,
        IUserReader? userReader = null,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _usage = usage;
        _counters = counters;
        _userReader = userReader;
        _currentUser = currentUser;
    }

    public async Task<Result<CreateApiKeyResult>> Handle(
        CreateApiKeyCommand request,
        CancellationToken ct
    )
    {
        await using var admission = new TenantCredentialAdmission(_unitOfWork);
        var denial = await admission.CheckAdditionalAsync(
            request.TenantId,
            _featureChecker,
            _usage,
            _counters,
            "ApiKey.QuotaExceeded",
            previousExpiryUtc: null,
            ct
        );
        if (denial is not null)
            return Result.Failure<CreateApiKeyResult>(denial);

        var issuedAt = DateTime.UtcNow;
        if (
            !CreateApiKeyCommand.TryResolveExpiry(request.ExpiryDays, issuedAt, out var expiresAt)
        )
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("ApiKey.InvalidExpiryDays", CreateApiKeyCommand.InvalidExpiryMessage)
            );
        }

        if (!Enum.IsDefined(request.Environment))
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation(
                    "ApiKey.InvalidEnvironment",
                    "Environment must be Production, Staging, or Development."
                )
            );
        }

        var useCase = ApiKeyMetadataAllowlist.NormalizeOptional(request.UseCase);
        var iconKey = ApiKeyMetadataAllowlist.NormalizeOptional(request.IconKey);
        var iconColor = ApiKeyMetadataAllowlist.NormalizeOptional(request.IconColor);

        if (!ApiKeyMetadataAllowlist.IsValidUseCase(useCase))
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("ApiKey.InvalidUseCase", "Unsupported API key use case.")
            );
        }

        if (!ApiKeyMetadataAllowlist.IsValidIconKey(iconKey))
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("ApiKey.InvalidIconKey", "Unsupported API key icon key.")
            );
        }

        if (!ApiKeyMetadataAllowlist.IsValidIconColor(iconColor))
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation("ApiKey.InvalidIconColor", "Unsupported API key icon color.")
            );
        }

        if (
            !ApiKeyAllowedOrigins.TryNormalize(
                request.AllowedOrigins,
                request.Environment,
                out var normalizedOrigins,
                out var originsError
            )
        )
        {
            return Result.Failure<CreateApiKeyResult>(
                Error.Validation(
                    "ApiKey.InvalidAllowedOrigins",
                    originsError ?? ApiKeyAllowedOrigins.InvalidMessage
                )
            );
        }

        Guid? ownerUserId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId.Trim());
            if (decryptedOwner is null || decryptedOwner == Guid.Empty || _userReader is null)
            {
                return Result.Failure<CreateApiKeyResult>(
                    Error.Validation(
                        "ApiKey.InvalidOwner",
                        "Owner must be an active member of the current tenant."
                    )
                );
            }

            var ownerCheck = await _userReader.GetByIdAsync(
                request.TenantId,
                decryptedOwner.Value,
                ct
            );
            if (!ownerCheck.IsSuccess)
            {
                return Result.Failure<CreateApiKeyResult>(
                    Error.Validation(
                        "ApiKey.InvalidOwner",
                        "Owner must be an active member of the current tenant."
                    )
                );
            }

            ownerUserId = decryptedOwner.Value;
        }
        else if (_currentUser?.Id is { } actorId && actorId != Guid.Empty)
        {
            ownerUserId = actorId;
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

        // Plain text wire prefix matches persisted Environment (never overrides auth lookup).
        var plainTextKey = $"{request.Environment.GetWirePrefix()}{secretPart}";
        var prefix = secretPart.Substring(0, 8);

        // 2. Hash the key securely using SHA256
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(plainTextKey));
        var keyHash = Convert.ToBase64String(hashedBytes);

        var apiKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Prefix = prefix,
            KeyHash = keyHash,
            Scopes = request.Scopes,
            ExpiresAt = expiresAt,
            TenantId = request.TenantId,
            CreatedAt = issuedAt,
            Description = request.Description ?? string.Empty,
            RateLimitPerMinute = request.RateLimitPerMinute,
            MonthlyQuota = request.MonthlyQuota,
            IpWhitelist = request.IpWhitelist,
            Environment = request.Environment,
            UseCase = useCase,
            IconKey = iconKey,
            IconColor = iconColor,
            AllowedOrigins = normalizedOrigins,
            OwnerUserId = ownerUserId,
            NotifyOnExpiry = request.NotifyOnExpiry,
            NotifyOnUnusualActivity = request.NotifyOnUnusualActivity,
        };

        await _repository.AddAsync(apiKey, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CreateApiKeyResult>.Success(
            new CreateApiKeyResult(plainTextKey, _idEncryption.Encrypt(apiKey.Id))
        );
    }
}
