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
        if (subjectType is not (SubjectType.User or SubjectType.CustomerAccount))
        {
            return new AnonymizationResult(
                ModuleName,
                0,
                Success: false,
                Error: "Unknown subject type."
            );
        }

        var maskedEmail = $"{anonymizedToken}@anonymized.invalid";
        var fieldsAnonymized = 0;

        try
        {
            if (subjectType == SubjectType.User)
            {
                var targetUser = await context
                    .Users.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                    )
                    .Select(a => new { a.IsProtected })
                    .FirstOrDefaultAsync(ct);

                if (targetUser is null)
                {
                    return new AnonymizationResult(ModuleName, 0, Success: true);
                }

                if (targetUser.IsProtected)
                {
                    return new AnonymizationResult(
                        ModuleName,
                        0,
                        Success: false,
                        Error: "Protected operators cannot be anonymized."
                    );
                }

                var updated = await context
                    .Users.IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId
                        && !a.IsProtected
                        && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                        && (
                            a.FirstName != anonymizedToken
                            || a.LastName != anonymizedToken
                            || a.Email != maskedEmail
                            || a.PhoneNumber != null
                        )
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(a => a.FirstName, anonymizedToken)
                                .SetProperty(a => a.LastName, anonymizedToken)
                                .SetProperty(a => a.Email, maskedEmail)
                                .SetProperty(a => a.PhoneNumber, (string?)null),
                        ct
                    );

                fieldsAnonymized += updated * 4;

                // Anonymize IP addresses and revoke active refresh tokens owned by the home-tenant user
                var nowUtc = DateTime.UtcNow;
                var ipUpdated = await context
                    .RefreshTokens.IgnoreQueryFilters()
                    .Where(t =>
                        t.UserId == subjectId
                        && (
                            !tenantId.HasValue
                            || (
                                t.User != null
                                && t.User.TenantId == tenantId.Value
                                && !t.User.IsProtected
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
                        e.UserId == subjectId
                        && (
                            !tenantId.HasValue
                            || (
                                e.User != null
                                && e.User.TenantId == tenantId.Value
                                && !e.User.IsProtected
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
                        && (
                            u.FirstName != anonymizedToken
                            || u.LastName != anonymizedToken
                            || u.Email != maskedEmail
                            || u.PhoneNumber != null
                        )
                    )
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(u => u.FirstName, anonymizedToken)
                                .SetProperty(u => u.LastName, anonymizedToken)
                                .SetProperty(u => u.Email, maskedEmail)
                                .SetProperty(u => u.PhoneNumber, (string?)null),
                        ct
                    );

                fieldsAnonymized += updated * 4;

                var customerAccountExternalDeleted = await context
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

                fieldsAnonymized += customerAccountExternalDeleted;
            }

            logger.LogInformation(
                "[Identity] Anonymized {Count} PII fields for subject {SubjectId}",
                fieldsAnonymized,
                subjectId
            );

            return new AnonymizationResult(ModuleName, fieldsAnonymized, Success: true);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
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
    /// <c>RecordsDeleted</c> and served to operators as evidence the obligation was met. A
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

        if (!expiryAction.Equals("Anonymize", StringComparison.OrdinalIgnoreCase))
        {
            return RetentionEnforcementOutcome.Processed(0);
        }

        try
        {
            // An optional email or a copied mask cannot prove this account was erased.
            var expired = context
                .CustomerAccounts.IgnoreQueryFilters()
                .AsTracking()
                .Where(a => a.TenantId == tenantId && a.IsDeleted && a.DeletedAt < cutoffDate);

            await foreach (var account in expired.AsAsyncEnumerable().WithCancellation(ct))
            {
                var token =
                    $"ANONYMIZED-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(account.Id.ToByteArray())).ToLowerInvariant()[..16]}";
                var email = $"{token}@anonymized.invalid";
                if (
                    account.FirstName == token
                    && account.LastName == token
                    && account.Email == email
                    && account.PhoneNumber == null
                )
                {
                    continue;
                }

                account.FirstName = token;
                account.LastName = token;
                account.Email = email;
                account.PhoneNumber = null;
                recordsProcessed++;
            }

            if (recordsProcessed > 0)
            {
                await context.SaveChangesAsync(ct);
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
