using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically revalidates DNS TXT ownership and routing for verified custom tenant domains
/// (<c>TENANT-DNS-TTL-01</c>). Applies a 48-hour / 3-strike grace window before automatically
/// revoking verification, evicting edge origin caches, and notifying administrators.
/// </summary>
[JobOwnership("Identity")]
public sealed class TenantDomainRevalidationJob : IAutoRegisteredJob
{
    internal const int FailureThresholdCount = 3;
    internal static readonly TimeSpan FailureGraceWindow = TimeSpan.FromHours(48);

    private readonly ITenantDomainRepository _domainRepository;
    private readonly IDnsVerificationService _dnsVerificationService;
    private readonly IVerifiedOriginEvaluator _verifiedOriginEvaluator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TenancySettings _tenancySettings;
    private readonly ILogger<TenantDomainRevalidationJob> _logger;
    private readonly IAuditService? _auditService;
    private readonly INotificationService? _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantDomainRevalidationJob"/> class.
    /// </summary>
    public TenantDomainRevalidationJob(
        ITenantDomainRepository domainRepository,
        IDnsVerificationService dnsVerificationService,
        IVerifiedOriginEvaluator verifiedOriginEvaluator,
        IUnitOfWork unitOfWork,
        IOptions<TenancySettings> tenancySettings,
        ILogger<TenantDomainRevalidationJob> logger,
        IAuditService? auditService = null,
        INotificationService? notificationService = null
    )
    {
        _domainRepository = domainRepository;
        _dnsVerificationService = dnsVerificationService;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
        _unitOfWork = unitOfWork;
        _tenancySettings = tenancySettings.Value;
        _logger = logger;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    /// <inheritdoc />
    public string JobId => "identity-tenant-domain-revalidation";

    /// <inheritdoc />
    public string CronExpression => "0 */6 * * *";

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var domains = await _domainRepository.GetActiveVerifiedCustomDomainsAsync(ct);
        if (domains.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var hasMutations = false;
        var domainsToEvict = new List<string>();

        foreach (var domain in domains)
        {
            DnsVerificationResult result;
            try
            {
                result = await _dnsVerificationService.VerifyDomainAsync(
                    domain.Domain,
                    domain.VerificationToken ?? string.Empty,
                    _tenancySettings.VerificationPrefix,
                    _tenancySettings.CnameTarget,
                    ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(
                    ex,
                    "DNS revalidation threw unexpectedly for tenant domain {Domain} ({DomainId}).",
                    domain.Domain,
                    domain.Id
                );
                continue;
            }

            if (result.IsVerified)
            {
                if (
                    domain.RevalidationFailureCount != 0
                    || domain.RevalidationFailedSinceUtc.HasValue
                    || domain.LastRevalidatedAt != now
                )
                {
                    domain.RevalidationFailureCount = 0;
                    domain.RevalidationFailedSinceUtc = null;
                    domain.LastRevalidatedAt = now;
                    _domainRepository.Update(domain);
                    hasMutations = true;
                }
                continue;
            }

            domain.RevalidationFailureCount++;
            domain.RevalidationFailedSinceUtc ??= now;
            domain.LastRevalidatedAt = now;

            var graceElapsed = now - domain.RevalidationFailedSinceUtc.Value >= FailureGraceWindow;
            var thresholdReached = domain.RevalidationFailureCount >= FailureThresholdCount;
            if (thresholdReached || graceElapsed)
            {
                domain.IsVerified = false;
                domain.VerifiedAt = null;
                domainsToEvict.Add(domain.Domain);

                if (_auditService is not null)
                {
                    await _auditService.LogSecurityEventAsync(
                        AuditEventTypes.TenantDomainDeactivatedDnsLoss,
                        JsonSerializer.Serialize(
                            new
                            {
                                TenantDomainId = domain.Id,
                                domain.TenantId,
                                domain.Domain,
                                domain.RevalidationFailureCount,
                                domain.RevalidationFailedSinceUtc,
                                Error = result.FailureReason,
                            }
                        ),
                        ct
                    );
                }

                if (_notificationService is not null)
                {
                    try
                    {
                        await _notificationService.SendAsync(
                            "Custom Domain Verification Lost",
                            $"Custom domain '{domain.Domain}' failed DNS ownership verification and has been unverified. Restore DNS TXT/CNAME records and re-verify in Workspace Settings.",
                            NotificationType.Warning,
                            NotificationTarget.Role,
                            tenantId: domain.TenantId,
                            category: NotificationCategory.Security,
                            actionUrl: "/settings/domains",
                            ct: ct
                        );
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed sending domain deactivation notification for {Domain}.",
                            domain.Domain
                        );
                    }
                }
            }
            else if (_auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.TenantDomainRevalidationFailed,
                    JsonSerializer.Serialize(
                        new
                        {
                            TenantDomainId = domain.Id,
                            domain.TenantId,
                            domain.Domain,
                            domain.RevalidationFailureCount,
                            domain.RevalidationFailedSinceUtc,
                            Error = result.FailureReason,
                        }
                    ),
                    ct
                );
            }

            _domainRepository.Update(domain);
            hasMutations = true;
        }

        if (hasMutations)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        foreach (var domainName in domainsToEvict)
        {
            await _verifiedOriginEvaluator.EvictDomainAsync(domainName, ct);
        }
    }
}
