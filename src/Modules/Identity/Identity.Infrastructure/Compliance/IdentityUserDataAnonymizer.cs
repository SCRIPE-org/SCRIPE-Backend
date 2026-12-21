using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Irreversibly anonymizes Identity module PII fields for DSR Erasure requests.
/// Replaces: FirstName, LastName, Email, PhoneNumber, IpAddress with ANONYMIZED-{token}.
/// Idempotent — safe to call multiple times.
/// </summary>
public class IdentityUserDataAnonymizer(
    IdentityDbContext context,
    ILogger<IdentityUserDataAnonymizer> logger
) : IUserDataAnonymizer
{
    /// <inheritdoc />
    public string ModuleName => "Identity";

    /// <inheritdoc />
    public async Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        string anonymizedToken,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var fieldsAnonymized = 0;

        try
        {
            if (subjectType == SubjectType.Admin)
            {
                var targetAdmin = await context
                    .Admins.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                    )
                    .Select(a => new { a.IsProtected })
                    .FirstOrDefaultAsync(ct);

                if (targetAdmin is null)
                {
                    return new AnonymizationResult(ModuleName, 0, Success: true);
                }

                if (targetAdmin.IsProtected)
                {
                    return new AnonymizationResult(
                        ModuleName,
                        0,
                        Success: false,
                        Error: "Protected administrators cannot be anonymized."
                    );
                }

                var updated = await context
                    .Admins.IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId
                        && !a.IsProtected
                        && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                        && !a.Email.StartsWith("ANONYMIZED-")
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(a => a.FirstName, anonymizedToken)
                                .SetProperty(a => a.LastName, anonymizedToken)
                                .SetProperty(a => a.Email, $"{anonymizedToken}@anonymized.invalid")
                                .SetProperty(a => a.PhoneNumber, (string?)null),
                        ct
                    );

                fieldsAnonymized += updated * 4;

                // Anonymize IP addresses and revoke active refresh tokens owned by the home-tenant admin
                var nowUtc = DateTime.UtcNow;
                var ipUpdated = await context
                    .RefreshTokens.IgnoreQueryFilters()
                    .Where(t =>
                        t.AdminId == subjectId
                        && (
                            !tenantId.HasValue
                            || (
                                t.Admin != null
                                && t.Admin.TenantId == tenantId.Value
                                && !t.Admin.IsProtected
                            )
                        )
                        && (
                            (t.IpAddress != null && !t.IpAddress.StartsWith("ANONYMIZED"))
                            || t.RevokedAt == null
                        )
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(t => t.IpAddress, "ANONYMIZED")
                                .SetProperty(t => t.RevokedAt, t => t.RevokedAt ?? nowUtc),
                        ct
                    );

                fieldsAnonymized += ipUpdated;

                // Remove linked ExternalLogins (which hold external IdP Email PII) within the verified tenant scope
                var externalDeleted = await context
                    .ExternalLogins.IgnoreQueryFilters()
                    .Where(e =>
                        e.AdminId == subjectId
                        && (
                            !tenantId.HasValue
                            || (
                                e.Admin != null
                                && e.Admin.TenantId == tenantId.Value
                                && !e.Admin.IsProtected
                            )
                        )
                    )
                    .ExecuteDeleteAsync(ct);

                fieldsAnonymized += externalDeleted;
            }
            else
            {
                var updated = await context
                    .CustomerAccounts.IgnoreQueryFilters()
                    .Where(u =>
                        u.Id == subjectId
                        && (!tenantId.HasValue || u.TenantId == tenantId.Value)
                        && u.Email != null
                        && !u.Email.StartsWith("ANONYMIZED-")
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(u => u.FirstName, anonymizedToken)
                                .SetProperty(u => u.LastName, anonymizedToken)
                                .SetProperty(u => u.Email, $"{anonymizedToken}@anonymized.invalid")
                                .SetProperty(u => u.PhoneNumber, (string?)null),
                        ct
                    );

                fieldsAnonymized += updated * 4;

                var userExternalDeleted = await context
                    .ExternalLogins.IgnoreQueryFilters()
                    .Where(e =>
                        e.CustomerAccountId == subjectId
                        && (
                            !tenantId.HasValue
                            || (
                                e.CustomerAccount != null
                                && e.CustomerAccount.TenantId == tenantId.Value
                            )
                        )
                    )
                    .ExecuteDeleteAsync(ct);

                fieldsAnonymized += userExternalDeleted;
            }

            logger.LogInformation(
                "[Identity] Anonymized {Count} PII fields for subject {SubjectId}",
                fieldsAnonymized,
                subjectId
            );

            return new AnonymizationResult(ModuleName, fieldsAnonymized, Success: true);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "[Identity] Anonymization failed for subject {SubjectId}",
                subjectId
            );
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }

    /// <summary>
    /// Enforces one retention category over Identity's own tables.
    ///
    /// <para>
    /// <b>Categories this module holds no data for are DECLINED, not answered with zero.</b> The
    /// <c>LoginHistory</c> branch previously returned a hardcoded <c>100</c> with the comment
    /// <c>// Simulated</c> and a log line stating a deletion had occurred. Nothing was deleted, and
    /// that number was written verbatim onto a persisted <c>RetentionExecution</c> row as
    /// <c>RecordsDeleted</c> and served to administrators as evidence the obligation was met. A
    /// missing feature leaves a gap; a placeholder count manufactures a compliance record.
    /// </para>
    ///
    /// <para>
    /// Identity has no login-history table. Login and failed-login events are <c>AuditLog</c> rows,
    /// which belong to the <c>AuditLogs</c> category and to whichever component owns audit retention
    /// — not here. So this declines the category and says why, which surfaces the misconfigured
    /// policy instead of hiding it behind a plausible number.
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

        // Compared against the one category this module genuinely enforces. Everything else is
        // declined by name -- including LoginHistory, which used to be answered with a fiction.
        if (category != RetentionCategoryNames.UserProfile)
        {
            return RetentionEnforcementOutcome.NotApplicable(
                category == RetentionCategoryNames.LoginHistory
                    ? "Identity has no login-history table. Login events are AuditLog rows and belong "
                        + "to the AuditLogs category, not to Identity."
                    : $"Identity holds no data for category '{category}'."
            );
        }

        try
        {
            {
                // Soft deleted users past retention period
                var deletedUsers = await context
                    .CustomerAccounts.IgnoreQueryFilters()
                    .Where(u =>
                        u.TenantId == tenantId
                        && u.IsDeleted
                        && u.DeletedAt < cutoffDate
                        && u.Email != null
                        && !u.Email.StartsWith("ANONYMIZED-")
                    )
                    .ToListAsync(ct);

                if (deletedUsers.Count != 0)
                {
                    if (expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var user in deletedUsers)
                        {
                            var token =
                                $"ANONYMIZED-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(user.Id.ToByteArray())).ToLowerInvariant()[..16]}";
                            user.FirstName = token;
                            user.LastName = token;
                            user.Email = $"{token}@anonymized.invalid";
                            user.PhoneNumber = null;
                        }

                        context.UpdateRange(deletedUsers);
                        await context.SaveChangesAsync(ct);
                        recordsProcessed = deletedUsers.Count;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Logged for context, then RETHROWN. Swallowing it and returning a count reported a failed
            // enforcement as a successful one: RetentionEnforcementJob only marks an execution
            // unsuccessful when an anonymizer THROWS.
            logger.LogError(
                ex,
                "[Identity] Retention enforcement failed for category {Category}",
                category
            );
            throw;
        }

        return RetentionEnforcementOutcome.Processed(recordsProcessed);
    }
}
