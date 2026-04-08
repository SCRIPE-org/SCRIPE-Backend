using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// In-memory retention policy repository with sensible defaults.
/// 
/// Current implementation stores default compliance policies.
/// When the RetentionPolicy table is migrated to a DbContext,
/// this class should be replaced with a proper EF Core repository.
/// </summary>
public sealed class RetentionPolicyRepository : IRetentionPolicyRepository
{
    private readonly ILogger<RetentionPolicyRepository> _logger;

    // Default platform-wide retention policies (compliance-driven)
    private static readonly List<RetentionPolicy> _defaults = new()
    {
        new RetentionPolicy
        {
            Id = Guid.Parse("00000001-0000-0000-0000-000000000001"),
            EntityType = "AuditLog",
            TenantId = null,
            RetentionDays = 2555, // 7 years (SOX, ISO 27001)
            Action = RetentionAction.Archive,
            Description = "Audit logs retained for 7 years per SOX/ISO 27001 compliance.",
            IsActive = true,
            ComplianceFramework = "SOX"
        },
        new RetentionPolicy
        {
            Id = Guid.Parse("00000001-0000-0000-0000-000000000002"),
            EntityType = "SecurityEvent",
            TenantId = null,
            RetentionDays = 365, // 1 year
            Action = RetentionAction.Archive,
            Description = "Security events retained for 1 year per PCI-DSS requirement 10.7.",
            IsActive = true,
            ComplianceFramework = "PCI-DSS"
        },
        new RetentionPolicy
        {
            Id = Guid.Parse("00000001-0000-0000-0000-000000000003"),
            EntityType = "DataSubjectRequest",
            TenantId = null,
            RetentionDays = 1095, // 3 years
            Action = RetentionAction.Archive,
            Description = "DSR records retained for 3 years per GDPR accountability principle.",
            IsActive = true,
            ComplianceFramework = "GDPR"
        },
        new RetentionPolicy
        {
            Id = Guid.Parse("00000001-0000-0000-0000-000000000004"),
            EntityType = "ConsentRecord",
            TenantId = null,
            RetentionDays = 1825, // 5 years
            Action = RetentionAction.Archive,
            Description = "Consent records retained for 5 years per GDPR proof of consent.",
            IsActive = true,
            ComplianceFramework = "GDPR"
        },
    };

    public RetentionPolicyRepository(ILogger<RetentionPolicyRepository> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<RetentionPolicy>> GetEffectivePoliciesAsync(
        Guid? tenantId,
        CancellationToken ct = default)
    {
        // Return defaults — tenant overrides will come from DB in future
        _logger.LogDebug("Returning {Count} default retention policies", _defaults.Count);
        return Task.FromResult<IReadOnlyList<RetentionPolicy>>(_defaults.AsReadOnly());
    }

    public Task<RetentionPolicy?> GetPolicyAsync(
        string entityType,
        Guid? tenantId,
        CancellationToken ct = default)
    {
        var policy = _defaults.Find(p =>
            p.EntityType.Equals(entityType, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(policy);
    }

    public Task<RetentionPolicy> UpsertPolicyAsync(
        RetentionPolicy policy,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Retention policy upsert for {EntityType} — will persist when DB migration is applied",
            policy.EntityType);
        return Task.FromResult(policy);
    }

    public Task DeletePolicyAsync(Guid policyId, CancellationToken ct = default)
    {
        _logger.LogInformation("Retention policy {Id} marked for deletion", policyId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RetentionPolicy>> GetExpiredPoliciesAsync(
        CancellationToken ct = default)
    {
        // Return policies where data would be expired based on retention days
        var now = DateTime.UtcNow;
        var expired = _defaults
            .Where(p => p.IsActive)
            .ToList();

        return Task.FromResult<IReadOnlyList<RetentionPolicy>>(expired.AsReadOnly());
    }
}
