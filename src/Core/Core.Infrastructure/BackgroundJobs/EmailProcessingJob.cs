using Core.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Recurring job that processes pending deferred emails across all providers.
/// </summary>
[JobOwnership("Identity")]
public partial class EmailProcessingJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailProcessingJob> _logger;

    public string JobId => "core-email-processing";
    public string CronExpression => "* * * * *";

    public EmailProcessingJob(IServiceScopeFactory scopeFactory, ILogger<EmailProcessingJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        LogProcessingEmails(_logger, JobId);

        using var scope = _scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<EmailJobProcessor>();
        await processor.ProcessPendingEmailsAsync(ct);
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "[{JobId}] Processing pending deferred emails"
    )]
    private static partial void LogProcessingEmails(ILogger logger, string jobId);

    #endregion
}
