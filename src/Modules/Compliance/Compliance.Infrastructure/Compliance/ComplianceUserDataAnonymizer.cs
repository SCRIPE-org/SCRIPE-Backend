using Core.Application.Abstractions.Compliance;
using Compliance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Providers;

/// <summary>
/// Irreversibly anonymizes Compliance module PII fields for DSR Erasure requests.
/// Replaces: SubjectEmail, RequesterNotes in DataSubjectRequests.
/// Replaces: IpAddress, UserAgent in ConsentRecords.
/// Idempotent — safe to call multiple times.
/// </summary>
public class ComplianceUserDataAnonymizer(
    ComplianceDbContext context,
    ILogger<ComplianceUserDataAnonymizer> logger
) : IUserDataAnonymizer
{
    public string ModuleName => "Compliance";

    public async Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId, SubjectType subjectType, string anonymizedToken, CancellationToken ct = default)
    {
        var fieldsAnonymized = 0;
        var domainSubjectType = (global::Compliance.Domain.Enums.SubjectType)subjectType;

        try
        {
            // 1. Anonymize DataSubjectRequests
            var dsrsUpdated = await context.DataSubjectRequests
                .IgnoreQueryFilters()
                .Where(d => d.SubjectId == subjectId && d.SubjectType == domainSubjectType && !d.SubjectEmail.StartsWith("ANONYMIZED-"))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.SubjectEmail, $"{anonymizedToken}@anonymized.invalid")
                    .SetProperty(d => d.RequesterNotes, "ANONYMIZED"),
                    ct);

            fieldsAnonymized += dsrsUpdated * 2;

            // 2. Anonymize ConsentRecords
            var consentsUpdated = await context.ConsentRecords
                .IgnoreQueryFilters()
                .Where(c => c.SubjectId == subjectId && c.SubjectType == domainSubjectType && c.IpAddress != null && !c.IpAddress.StartsWith("ANONYMIZED"))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.IpAddress, "ANONYMIZED")
                    .SetProperty(c => c.UserAgent, "ANONYMIZED"),
                    ct);

            fieldsAnonymized += consentsUpdated * 2;

            logger.LogInformation(
                "[Compliance] Anonymized {Count} PII fields for subject {SubjectId}",
                fieldsAnonymized, subjectId);

            return new AnonymizationResult(ModuleName, fieldsAnonymized, Success: true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Compliance] Anonymization failed for subject {SubjectId}", subjectId);
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }

    public async Task<int> EnforceRetentionPolicyAsync(Guid tenantId, string category, int retentionDays, string expiryAction, CancellationToken ct = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var recordsProcessed = 0;

        try
        {
            if (category == "ConsentHistory")
            {
                if (expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
                {
                    var consentsUpdated = await context.ConsentRecords
                        .IgnoreQueryFilters()
                        .Where(c => c.TenantId == tenantId && c.RecordedAt < cutoffDate && c.IpAddress != null && !c.IpAddress.StartsWith("ANONYMIZED"))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(c => c.IpAddress, "ANONYMIZED")
                            .SetProperty(c => c.UserAgent, "ANONYMIZED"),
                            ct);

                    recordsProcessed += consentsUpdated;
                }
            }
            else if (category == "DSRHistory")
            {
                if (expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
                {
                    // For DSRs, we look at the CreatedAt
                    var dsrsUpdated = await context.DataSubjectRequests
                        .IgnoreQueryFilters()
                        .Where(d => d.TenantId == tenantId && d.CreatedAt < cutoffDate && !d.SubjectEmail.StartsWith("ANONYMIZED-"))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(d => d.SubjectEmail, $"ANONYMIZED-{Guid.NewGuid():N}@anonymized.invalid")
                            .SetProperty(d => d.RequesterNotes, "ANONYMIZED"),
                            ct);

                    recordsProcessed += dsrsUpdated;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Compliance] Retention enforcement failed for category {Category}", category);
        }

        return recordsProcessed;
    }
}
