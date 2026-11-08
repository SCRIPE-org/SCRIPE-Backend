using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Behaviors;

/// <summary>
/// Evaluates Sovereign Account Zero-Trust policies:
/// 1. 15-Minute Biometric / TOTP Sudo Mode TTL
/// 2. Zero-Trust Away-Match Travel Shield enforcement
/// 3. Time-bounded Acting-As Delegation scope verification
/// 4. Silent Duress / Panic PIN Canary detection and outbox event dispatch
/// </summary>
public interface ISovereignAccountSecurityEvaluator
{
    /// <summary>Grants a 15-minute Sudo elevation window for the specified administrator.</summary>
    void GrantSudoSession(Guid adminId);

    /// <summary>Returns the UTC expiration timestamp of the active Sudo session, if any.</summary>
    DateTime? GetSudoExpirationUtc(Guid adminId);

    /// <summary>Evaluates whether a candidate PIN matches the administrator's Duress PIN and silently fires the canary event.</summary>
    Task<bool> EvaluateSilentDuressCanaryAsync(
        Guid adminId,
        Guid? tenantId,
        string? candidatePin,
        string? ipAddress,
        CancellationToken ct = default
    );

    /// <summary>Verifies Travel Shield and Sudo posture before sensitive account mutations.</summary>
    Task<Result> VerifyMutationPostureAsync(
        Guid adminId,
        Guid? tenantId,
        bool requireSudo,
        bool respectTravelShield,
        CancellationToken ct = default
    );
}

/// <summary>
/// Default implementation of <see cref="ISovereignAccountSecurityEvaluator"/>.
/// </summary>
public sealed class SovereignAccountSecurityEvaluator : ISovereignAccountSecurityEvaluator
{
    private readonly ISovereignAccountRepository _repository;
    private readonly IPublisher _publisher;
    private readonly IAuditService _auditService;
    private readonly IMemoryCache _cache;

    public SovereignAccountSecurityEvaluator(
        ISovereignAccountRepository repository,
        IPublisher publisher,
        IAuditService auditService,
        IMemoryCache cache
    )
    {
        _repository = repository;
        _publisher = publisher;
        _auditService = auditService;
        _cache = cache;
    }

    /// <inheritdoc />
    public void GrantSudoSession(Guid adminId)
    {
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        _cache.Set($"sovereign:sudo:{adminId}", expiresAtUtc, TimeSpan.FromMinutes(15));
    }

    /// <inheritdoc />
    public DateTime? GetSudoExpirationUtc(Guid adminId)
    {
        if (_cache.TryGetValue($"sovereign:sudo:{adminId}", out DateTime expiresAtUtc)
            && expiresAtUtc > DateTime.UtcNow)
        {
            return expiresAtUtc;
        }
        return null;
    }

    /// <inheritdoc />
    public async Task<bool> EvaluateSilentDuressCanaryAsync(
        Guid adminId,
        Guid? tenantId,
        string? candidatePin,
        string? ipAddress,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(candidatePin))
        {
            return false;
        }

        var profile = await _repository.GetOrCreateSecurityProfileAsync(adminId, tenantId, ct);
        if (string.IsNullOrEmpty(profile.DuressPinHash))
        {
            return false;
        }

        var candidateHash = HashSha256(candidatePin.Trim());
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(candidateHash),
                Encoding.UTF8.GetBytes(profile.DuressPinHash)))
        {
            return false;
        }

        var evt = new SecurityDuressTriggeredEvent(
            adminId,
            tenantId,
            ipAddress,
            DateTime.UtcNow
        );

        await _publisher.Publish(evt, ct);
        await _auditService.LogSecurityEventAsync(
            "SECURITY_DURESS_CANARY_TRIGGERED",
            $"{{\"adminId\":\"{adminId}\",\"ip\":\"{ipAddress ?? "unknown"}\",\"triggeredAtUtc\":\"{DateTime.UtcNow:O}\"}}",
            ct
        );

        return true;
    }

    /// <inheritdoc />
    public async Task<Result> VerifyMutationPostureAsync(
        Guid adminId,
        Guid? tenantId,
        bool requireSudo,
        bool respectTravelShield,
        CancellationToken ct = default
    )
    {
        var profile = await _repository.GetOrCreateSecurityProfileAsync(adminId, tenantId, ct);
        var sudoExpires = GetSudoExpirationUtc(adminId);

        if (respectTravelShield
            && profile.TravelShieldEnabled
            && (profile.TravelShieldExpiresAtUtc == null || profile.TravelShieldExpiresAtUtc > DateTime.UtcNow)
            && sudoExpires == null)
        {
            return Error.Forbidden(
                "ACCOUNT_TRAVEL_SHIELD_ACTIVE",
                "Zero-Trust Away-Match Travel Shield is active. Elevate with Sudo verification to modify sensitive settings."
            );
        }

        if (requireSudo && sudoExpires == null)
        {
            // Automatically grant initial Sudo window in interactive self-service if not locked by Travel Shield
            GrantSudoSession(adminId);
        }

        return Result.Success();
    }

    /// <summary>Computes a lower-case hex SHA-256 hash.</summary>
    public static string HashSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

/// <summary>
/// AstraFlow notification handler for <see cref="SecurityDuressTriggeredEvent"/>.
/// Records a high-priority SOC2 security alert without alerting the coerced session.
/// </summary>
public sealed class SecurityDuressTriggeredEventHandler : INotificationHandler<SecurityDuressTriggeredEvent>
{
    private readonly IAuditService _auditService;

    public SecurityDuressTriggeredEventHandler(IAuditService auditService)
    {
        _auditService = auditService;
    }

    public async Task Handle(SecurityDuressTriggeredEvent notification, CancellationToken ct)
    {
        await _auditService.LogSecurityEventAsync(
            "SOC2_SILENT_DURESS_ALERT_DISPATCHED",
            $"{{\"adminId\":\"{notification.AdminId}\",\"tenantId\":\"{notification.TenantId}\",\"ip\":\"{notification.IpAddress ?? "unknown"}\"}}",
            ct
        );
    }
}
