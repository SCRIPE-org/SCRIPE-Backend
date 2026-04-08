using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodic key rotation check.
/// Runs daily — checks if field encryption key rotation is overdue
/// and logs warnings/alerts if approaching the rotation deadline.
///
/// Schedule: Daily at 4:00 AM UTC (after backup and audit archival jobs).
/// </summary>
public sealed class KeyRotationJob : RecurringJobBase
{
    private readonly IConfiguration _configuration;

    public KeyRotationJob(
        IConfiguration configuration,
        ILogger<KeyRotationJob> logger
    )
        : base(logger)
    {
        _configuration = configuration;
    }

    public override string JobId => "nexora-key-rotation-check";

    protected override Task ExecuteJobAsync(CancellationToken ct)
    {
        var rotationIntervalDays = _configuration.GetValue("FieldEncryption:RotationIntervalDays", 90);
        var alertDays = _configuration.GetValue("FieldEncryption:RotationAlertDays", 14);
        var lastRotation = _configuration.GetValue<DateTime?>("FieldEncryption:LastRotatedAt", null);

        if (lastRotation == null)
        {
            Logger.LogInformation(
                "[KeyRotation] No rotation history found. Key rotation tracking will begin from first manual rotation."
            );
            return Task.CompletedTask;
        }

        var daysSinceRotation = (DateTime.UtcNow - lastRotation.Value).TotalDays;

        if (daysSinceRotation > rotationIntervalDays)
        {
            Logger.LogWarning(
                "[KeyRotation] ⚠️ Key rotation OVERDUE! Last rotation: {LastRotation:yyyy-MM-dd} ({Days} days ago). "
                + "Interval: {Interval} days. Run key rotation immediately.",
                lastRotation.Value,
                (int)daysSinceRotation,
                rotationIntervalDays
            );
        }
        else if (daysSinceRotation > rotationIntervalDays - alertDays)
        {
            Logger.LogWarning(
                "[KeyRotation] Key rotation approaching deadline. Last rotation: {LastRotation:yyyy-MM-dd} ({Days} days ago). "
                + "Due in {DaysRemaining} days.",
                lastRotation.Value,
                (int)daysSinceRotation,
                (int)(rotationIntervalDays - daysSinceRotation)
            );
        }
        else
        {
            Logger.LogInformation(
                "[KeyRotation] Key rotation on schedule. Last rotation: {LastRotation:yyyy-MM-dd}. "
                + "Next rotation in {DaysRemaining} days.",
                lastRotation.Value,
                (int)(rotationIntervalDays - daysSinceRotation)
            );
        }

        return Task.CompletedTask;
    }
}
