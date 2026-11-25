using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions.Compliance;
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
        Guid subjectId,
        SubjectType subjectType,
        string anonymizedToken,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var fieldsAnonymized = 0;
        var domainSubjectType = (global::Compliance.Domain.Enums.SubjectType)subjectType;

        try
        {
            // 1. Anonymize DataSubjectRequests within verified tenant scope
            var dsrsUpdated = await context
                .DataSubjectRequests.IgnoreQueryFilters()
                .Where(d =>
                    d.SubjectId == subjectId
                    && d.SubjectType == domainSubjectType
                    && (!tenantId.HasValue || d.TenantId == tenantId.Value)
                    && !d.SubjectEmail.StartsWith("ANONYMIZED-")
                )
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(d => d.SubjectEmail, $"{anonymizedToken}@anonymized.invalid")
                            .SetProperty(d => d.RequesterNotes, "ANONYMIZED"),
                    ct
                );

            fieldsAnonymized += dsrsUpdated * 2;

            // 2. Anonymize ConsentRecords within verified tenant scope
            var consentsUpdated = await context
                .ConsentRecords.IgnoreQueryFilters()
                .Where(c =>
                    c.SubjectId == subjectId
                    && c.SubjectType == domainSubjectType
                    && (!tenantId.HasValue || c.TenantId == tenantId.Value)
                    && c.IpAddress != null
                    && !c.IpAddress.StartsWith("ANONYMIZED")
                )
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(c => c.IpAddress, "ANONYMIZED")
                            .SetProperty(c => c.UserAgent, "ANONYMIZED"),
                    ct
                );

            fieldsAnonymized += consentsUpdated * 2;

            logger.LogInformation(
                "[Compliance] Anonymized {Count} PII fields for subject {SubjectId}",
                fieldsAnonymized,
                subjectId
            );

            return new AnonymizationResult(ModuleName, fieldsAnonymized, Success: true);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "[Compliance] Anonymization failed for subject {SubjectId}",
                subjectId
            );
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }

    /// <summary>
    /// Whether this module owns the given retention category, and if not, why not.
    ///
    /// <para>
    /// <b>Deliberately pure and deliberately public.</b> The defect this replaced was entirely in the
    /// GUARD, not in the anonymization bodies — two string literals that were not
    /// <c>RetentionCategory</c> members, so neither branch could ever run. Separating the decision
    /// from the work makes branch reachability provable by a plain unit test, which matters here
    /// because the bodies use <c>ExecuteUpdateAsync</c> and cannot run under EF's in-memory provider
    /// at all. Testing the guard is testing the thing that broke.
    /// </para>
    /// </summary>
    /// <param name="category">A stringified <c>RetentionCategory</c> member name, as the job passes it.</param>
    /// <param name="parsed">The parsed member, when owned.</param>
    /// <param name="declineReason">Populated only when the result is false.</param>
    public static bool OwnsCategory(
        string category,
        out global::Compliance.Domain.Enums.RetentionCategory parsed,
        out string? declineReason
    )
    {
        if (!Enum.TryParse(category, ignoreCase: false, out parsed))
        {
            declineReason = $"'{category}' is not a RetentionCategory member.";
            return false;
        }

        if (
            parsed
            is not (
                global::Compliance.Domain.Enums.RetentionCategory.ConsentRecords
                or global::Compliance.Domain.Enums.RetentionCategory.DsrRecords
            )
        )
        {
            declineReason = $"Compliance holds no data for category '{parsed}'.";
            return false;
        }

        declineReason = null;
        return true;
    }

    /// <summary>
    /// Enforces one retention category over Compliance's own tables.
    ///
    /// <para>
    /// The category arrives as a string (see the interface for why), so it is parsed back into
    /// <see cref="global::Compliance.Domain.Enums.RetentionCategory"/> here and compared against real members. Both branches below
    /// were previously guarded by the literals <c>"ConsentHistory"</c> and <c>"DSRHistory"</c>,
    /// neither of which is a member of that enum — so neither branch could ever run, and the nightly
    /// job recorded a successful, zero-record execution every time. The bodies were correct all
    /// along; only the guards were unreachable.
    /// </para>
    /// </summary>
    public async Task<RetentionEnforcementOutcome> EnforceRetentionPolicyAsync(
        Guid tenantId,
        string category,
        int retentionDays,
        string expiryAction,
        CancellationToken ct = default
    )
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var recordsProcessed = 0;

        // Parsed, not string-compared. A category this module does not own must be DECLINED, not
        // silently answered with zero -- that ambiguity is what hid the two dead branches.
        if (!OwnsCategory(category, out var parsed, out var declineReason))
        {
            return RetentionEnforcementOutcome.NotApplicable(declineReason!);
        }

        try
        {
            if (parsed == global::Compliance.Domain.Enums.RetentionCategory.ConsentRecords)
            {
                if (expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
                {
                    var consentsUpdated = await context
                        .ConsentRecords.IgnoreQueryFilters()
                        .Where(c =>
                            c.TenantId == tenantId
                            && c.RecordedAt < cutoffDate
                            && c.IpAddress != null
                            && !c.IpAddress.StartsWith("ANONYMIZED")
                        )
                        .ExecuteUpdateAsync(
                            s =>
                                s.SetProperty(c => c.IpAddress, "ANONYMIZED")
                                    .SetProperty(c => c.UserAgent, "ANONYMIZED"),
                            ct
                        );

                    recordsProcessed += consentsUpdated;
                }
            }
            else if (parsed == global::Compliance.Domain.Enums.RetentionCategory.DsrRecords)
            {
                if (expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
                {
                    // For DSRs, we look at the CreatedAt
                    var dsrsUpdated = await context
                        .DataSubjectRequests.IgnoreQueryFilters()
                        .Where(d =>
                            d.TenantId == tenantId
                            && d.CreatedAt < cutoffDate
                            && !d.SubjectEmail.StartsWith("ANONYMIZED-")
                        )
                        .ExecuteUpdateAsync(
                            s =>
                                s.SetProperty(
                                        d => d.SubjectEmail,
                                        $"ANONYMIZED-{Guid.NewGuid():N}@anonymized.invalid"
                                    )
                                    .SetProperty(d => d.RequesterNotes, "ANONYMIZED"),
                            ct
                        );

                    recordsProcessed += dsrsUpdated;
                }
            }
        }
        catch (Exception ex)
        {
            // Logged for the category context, then RETHROWN. Swallowing it here and returning a
            // Processed outcome reported a failed enforcement as a successful one: RetentionEnforcementJob
            // only marks an execution unsuccessful when an anonymizer THROWS, so a swallowed database
            // failure produced a green execution row claiming the retention obligation was met.
            logger.LogError(
                ex,
                "[Compliance] Retention enforcement failed for category {Category}",
                category
            );
            throw;
        }

        return RetentionEnforcementOutcome.Processed(recordsProcessed);
    }
}
