using Core.Domain.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Cleans up expired QR login sessions and WebAuthn challenges.
/// Runs every 15 minutes to keep ephemeral tables lean.
/// </summary>
[JobOwnership("Identity")]
public class AuthSessionCleanupJob(
    IQrLoginSessionRepository qrSessionRepository,
    IWebAuthnChallengeRepository challengeRepository,
    IUnitOfWork unitOfWork,
    ILogger<AuthSessionCleanupJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "identity-auth-session-cleanup";

    /// <inheritdoc />
    public string CronExpression => "*/15 * * * *"; // Every 15 minutes

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        // Clean up expired QR sessions
        var qrDeleted = await qrSessionRepository.DeleteExpiredSessionsAsync(ct);
        if (qrDeleted > 0)
        {
            logger.LogInformation("Cleaned up {Count} expired QR login sessions", qrDeleted);
        }

        // Clean up expired/used WebAuthn challenges
        var challengesDeleted = await challengeRepository.DeleteExpiredAsync(ct);
        if (challengesDeleted > 0)
        {
            logger.LogInformation(
                "Cleaned up {Count} expired WebAuthn challenges",
                challengesDeleted
            );
        }

        if (qrDeleted > 0 || challengesDeleted > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
    }
}
