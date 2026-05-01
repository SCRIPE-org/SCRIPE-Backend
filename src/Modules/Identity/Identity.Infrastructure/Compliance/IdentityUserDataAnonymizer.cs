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
    public string ModuleName => "Identity";

    public async Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId, SubjectType subjectType, string anonymizedToken, CancellationToken ct = default)
    {
        var fieldsAnonymized = 0;

        try
        {
            if (subjectType == SubjectType.Admin)
            {
                var updated = await context.Admins
                    .Where(a => a.Id == subjectId && !a.Email.StartsWith("ANONYMIZED-"))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(a => a.FirstName, anonymizedToken)
                        .SetProperty(a => a.LastName, anonymizedToken)
                        .SetProperty(a => a.Email, $"{anonymizedToken}@anonymized.invalid")
                        .SetProperty(a => a.PhoneNumber, (string?)null),
                        ct);

                fieldsAnonymized += updated * 4;

                // Anonymize IP addresses in refresh tokens
                var ipUpdated = await context.RefreshTokens
                    .Where(t => t.AdminId == subjectId && t.IpAddress != null && !t.IpAddress.StartsWith("ANONYMIZED"))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.IpAddress, "ANONYMIZED"),
                        ct);

                fieldsAnonymized += ipUpdated;
            }
            else
            {
                var updated = await context.Users
                    .Where(u => u.Id == subjectId && u.Email != null && !u.Email.StartsWith("ANONYMIZED-"))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(u => u.FirstName, anonymizedToken)
                        .SetProperty(u => u.LastName, anonymizedToken)
                        .SetProperty(u => u.Email, $"{anonymizedToken}@anonymized.invalid")
                        .SetProperty(u => u.PhoneNumber, (string?)null),
                        ct);

                fieldsAnonymized += updated * 4;
            }

            logger.LogInformation(
                "[Identity] Anonymized {Count} PII fields for subject {SubjectId}",
                fieldsAnonymized, subjectId);

            return new AnonymizationResult(ModuleName, fieldsAnonymized, Success: true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Identity] Anonymization failed for subject {SubjectId}", subjectId);
            return new AnonymizationResult(ModuleName, 0, Success: false, Error: ex.Message);
        }
    }
}
