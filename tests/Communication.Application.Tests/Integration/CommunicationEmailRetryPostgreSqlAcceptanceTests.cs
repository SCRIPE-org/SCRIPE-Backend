using System.Net;
using System.Threading;
using Communication.Application.Abstractions;
using Communication.Domain.Interfaces;
using Communication.Infrastructure.BackgroundJobs;
using Communication.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Communication.Application.Tests.Integration;

/// <summary>
/// Verifies Communication's system retry candidate query against the approved local scratch DB.
/// Rows are synthetic, uniquely identified, and deleted after the test.
/// </summary>
public sealed class CommunicationEmailRetryPostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_COMMUNICATION_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ALLMODULES_20261023_TEST";

    [CommunicationPostgreSqlFact]
    public async Task RetryQuery_IncludesTenantRowsAndExcludesIneligibleMessagesWithoutStarvation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var rows = new[]
        {
            CreateEmail(tenantA, now.AddMinutes(-5)),
            CreateEmail(tenantB, now.AddMinutes(-4)),
            CreateEmail(tenantA, now.AddMinutes(-3), templateKey: "PASSWORD-RESET"),
            CreateEmail(tenantB, now.AddMinutes(-2), attachments: "/synthetic/attachment.pdf"),
            CreateEmail(tenantB, now.AddMinutes(-1), retryCount: 3),
            CreateEmail(tenantA, now, status: EmailDeliveryStatus.Pending),
            CreateEmail(tenantB, now.AddSeconds(1), isDeleted: true),
        };

        try
        {
            await using (var setup = CreateContext(connectionString))
            {
                await setup.Database.MigrateAsync();
                setup.SentEmailLogs.AddRange(rows);
                await setup.SaveChangesAsync();
            }

            await using var context = CreateContext(connectionString);
            var repository = new SentEmailLogRepository(context);
            var candidates = await (
                (ICommunicationEmailRetryRepository)repository
            ).GetRetryableFailedEmailsAsync(
                50,
                ["password-reset", "email-verification"],
                now.AddMinutes(-15)
            );

            Assert.Equal(rows.Take(2).Select(row => row.Id), candidates.Select(row => row.Id));
            Assert.Equal(new[] { tenantA, tenantB }, candidates.Select(row => row.TenantId!.Value));
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString);
            var ids = rows.Select(row => row.Id).ToArray();
            await cleanup
                .SentEmailLogs.IgnoreQueryFilters()
                .Where(row => ids.Contains(row.Id))
                .ExecuteDeleteAsync();
        }
    }

    [CommunicationPostgreSqlFact]
    public async Task ConcurrentRetryJobs_ClaimOneMessageAndPersistOneAttempt()
    {
        var connectionString = RequireApprovedConnection();
        var now = DateTime.UtcNow;
        var email = CreateEmail(Guid.NewGuid(), now.AddMinutes(-1));
        var schemaReady = false;

        try
        {
            await using (var setup = CreateContext(connectionString))
            {
                await setup.Database.MigrateAsync();
                schemaReady = true;
                setup.SentEmailLogs.Add(email);
                await setup.SaveChangesAsync();
            }

            await using var firstContext = CreateContext(connectionString);
            await using var secondContext = CreateContext(connectionString);
            var sender = new CountingEmailSender();
            var barrier = new RetryFetchBarrier();
            var firstRepository = new SentEmailLogRepository(firstContext);
            var secondRepository = new SentEmailLogRepository(secondContext);

            var firstJob = CreateJob(
                new RetryFetchBarrierRepository(firstRepository, barrier),
                firstRepository,
                new DeliveryAttemptRepository(firstContext),
                new CommunicationUnitOfWork(firstContext),
                sender
            );
            var secondJob = CreateJob(
                new RetryFetchBarrierRepository(secondRepository, barrier),
                secondRepository,
                new DeliveryAttemptRepository(secondContext),
                new CommunicationUnitOfWork(secondContext),
                sender
            );

            await Task.WhenAll(firstJob.ExecuteAsync(), secondJob.ExecuteAsync());

            await using var verification = CreateContext(connectionString);
            var persistedEmail = await verification
                .SentEmailLogs.IgnoreQueryFilters()
                .SingleAsync(row => row.Id == email.Id);
            var attemptCount = await verification.DeliveryAttempts.CountAsync(attempt =>
                attempt.SentEmailLogId == email.Id
            );

            Assert.Equal(1, sender.SendCount);
            Assert.Equal(EmailDeliveryStatus.Sent, persistedEmail.Status);
            Assert.Equal(1, persistedEmail.RetryCount);
            Assert.Null(
                verification
                    .Entry(persistedEmail)
                    .Property<DateTime?>("RetryClaimedAt")
                    .CurrentValue
            );
            Assert.Equal(1, attemptCount);
        }
        finally
        {
            if (schemaReady)
            {
                await using var cleanup = CreateContext(connectionString);
                await cleanup
                    .SentEmailLogs.IgnoreQueryFilters()
                    .Where(row => row.Id == email.Id)
                    .ExecuteDeleteAsync();
            }
        }
    }

    private static MessageRetryJob CreateJob(
        ICommunicationEmailRetryRepository retryRepository,
        ISentEmailLogRepository logRepository,
        IDeliveryAttemptRepository attemptRepository,
        ICommunicationUnitOfWork unitOfWork,
        IEmailSender sender
    ) =>
        new(
            retryRepository,
            logRepository,
            attemptRepository,
            sender,
            unitOfWork,
            NullLogger<MessageRetryJob>.Instance
        );

    private sealed class RetryFetchBarrier
    {
        private readonly TaskCompletionSource _bothWorkersFetched = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public async Task<IReadOnlyList<SentEmailLog>> SynchronizeAsync(
            Task<IReadOnlyList<SentEmailLog>> candidates,
            CancellationToken ct
        )
        {
            var result = await candidates;
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothWorkersFetched.TrySetResult();
            await _bothWorkersFetched.Task.WaitAsync(ct);
            return result;
        }
    }

    private sealed class RetryFetchBarrierRepository(
        ICommunicationEmailRetryRepository inner,
        RetryFetchBarrier barrier
    ) : ICommunicationEmailRetryRepository
    {
        public Task<IReadOnlyList<SentEmailLog>> GetRetryableFailedEmailsAsync(
            int batchSize,
            IReadOnlyCollection<string> excludedTemplateKeys,
            DateTime retryClaimExpiresBefore,
            CancellationToken ct = default
        ) =>
            barrier.SynchronizeAsync(
                inner.GetRetryableFailedEmailsAsync(
                    batchSize,
                    excludedTemplateKeys,
                    retryClaimExpiresBefore,
                    ct
                ),
                ct
            );

        public Task<SentEmailLog?> TryClaimFailedEmailRetryAsync(
            Guid emailId,
            int expectedRetryCount,
            IReadOnlyCollection<string> excludedTemplateKeys,
            DateTime retryClaimExpiresBefore,
            DateTime claimedAt,
            CancellationToken ct = default
        ) =>
            inner.TryClaimFailedEmailRetryAsync(
                emailId,
                expectedRetryCount,
                excludedTemplateKeys,
                retryClaimExpiresBefore,
                claimedAt,
                ct
            );

        public void ReleaseFailedEmailRetryClaim(SentEmailLog email) =>
            inner.ReleaseFailedEmailRetryClaim(email);
    }

    private sealed class CountingEmailSender : IEmailSender
    {
        private int _sendCount;

        public int SendCount => Volatile.Read(ref _sendCount);

        public IEmailSender ForRole(EmailSenderRole role) => this;

        public Task SendEmailAsync(
            string recipient,
            string subject,
            string body,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException("The retry job should use the full email overload.");

        public Task SendEmailAsync(
            string recipient,
            string subject,
            string body,
            IEnumerable<string>? cc,
            IEnumerable<string>? bcc,
            IEnumerable<EmailAttachment>? attachments = null,
            CancellationToken cancellationToken = default
        )
        {
            Interlocked.Increment(ref _sendCount);
            return Task.CompletedTask;
        }

        public Task SendTemplatedEmailAsync(
            string recipient,
            string templateName,
            IDictionary<string, string> templateData,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException("The retry job should use the full email overload.");
    }

    private static PostgreSqlCommunicationDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCommunicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new PostgreSqlCommunicationDbContext(
            options,
            new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            }
        );
    }

    private static SentEmailLog CreateEmail(
        Guid tenantId,
        DateTime createdAt,
        string? templateKey = null,
        string? attachments = null,
        int retryCount = 0,
        EmailDeliveryStatus status = EmailDeliveryStatus.Failed,
        bool isDeleted = false
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            To = $"retry-{Guid.NewGuid():N}@example.test",
            Subject = "Synthetic retry acceptance",
            Body = "Synthetic body",
            SentByAdminId = Guid.NewGuid(),
            TemplateKey = templateKey,
            Attachments = attachments,
            RetryCount = retryCount,
            Status = status,
            CreatedAt = createdAt,
            ScheduledAt = createdAt,
            IsDeleted = isDeleted,
        };

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved loopback PostgreSQL scratch database."
            );
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(parsed.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Communication retry acceptance requires the exact approved loopback scratch database."
            );
        }

        return connectionString;
    }
}

public sealed class CommunicationPostgreSqlFactAttribute : FactAttribute
{
    public CommunicationPostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    CommunicationEmailRetryPostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                "Set SCRIPE_COMMUNICATION_POSTGRESQL_TEST to the approved loopback scratch database.";
        }
    }
}
