using System.Net;
using AstraFlow.Assertions;
using Communication.Application.Abstractions;
using Communication.Domain.Interfaces;
using Communication.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests.Email;

/// <summary>
/// Regression tests verifying <see cref="MessageRetryJob"/> one-time-token exclusions,
/// permanent-failure fast-fail, and <see cref="EmailQueueWorker"/> bounded transient retry.
/// </summary>
public sealed class EmailRetryAndQueueWorkerResilienceTests
{
    [Fact]
    public async Task MessageRetryJob_FastFailsPermanentDeliveryException_AndExcludesAllAuthTokenTemplates()
    {
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("AccountSetup");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("PasswordReset");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("PasswordResetMagicLink");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("EmailVerification");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("SignupVerification");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("MagicLinkLogin");
        MessageRetryJob.OneTimeTokenTemplateKeys.Should().Contain("TwoFactorCode");

        var log = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            To = "user@ahly.com",
            Subject = "Notice",
            Body = "<p>Hi</p>",
            Status = EmailDeliveryStatus.Failed,
            RetryCount = 1,
            SenderRole = EmailSenderRole.Ops,
        };

        var retryRepo = Substitute.For<ICommunicationEmailRetryRepository>();
        retryRepo
            .GetRetryableFailedEmailsAsync(
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([log]);
        retryRepo
            .TryClaimFailedEmailRetryAsync(
                log.Id,
                1,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(log);

        var sender = Substitute.For<IEmailSender>();
        sender.ForRole(Arg.Any<EmailSenderRole>()).Returns(sender);
        sender
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IEnumerable<string>?>(),
                Arg.Any<IEnumerable<string>?>(),
                Arg.Any<IEnumerable<EmailAttachment>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task>(_ =>
                throw new PermanentEmailDeliveryException(
                    "Resend",
                    "Invalid API key",
                    HttpStatusCode.Unauthorized,
                    isConfigurationError: true
                )
            );

        var job = new MessageRetryJob(
            retryRepo,
            Substitute.For<ISentEmailLogRepository>(),
            Substitute.For<IDeliveryAttemptRepository>(),
            sender,
            Substitute.For<ICommunicationUnitOfWork>(),
            Substitute.For<ILogger<MessageRetryJob>>()
        );

        await job.ExecuteAsync(CancellationToken.None);

        log.RetryCount.Should().Be(3);
    }

    [Fact]
    public async Task EmailQueueWorker_RetriesTransientFailure_AndSkipsRetryOnPermanentFailure()
    {
        var transientAttempts = 0;
        var sender = Substitute.For<IEmailSender>();
        sender.ForRole(Arg.Any<EmailSenderRole>()).Returns(sender);
        sender
            .SendEmailAsync(
                "transient@ahly.com",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                transientAttempts++;
                if (transientAttempts < 3)
                    throw new EmailDeliveryException(
                        "Resend",
                        "503",
                        HttpStatusCode.ServiceUnavailable
                    );
                return Task.CompletedTask;
            });

        var permanentAttempts = 0;
        sender
            .SendEmailAsync(
                "perm@ahly.com",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task>(_ =>
            {
                permanentAttempts++;
                throw new PermanentEmailDeliveryException(
                    "Resend",
                    "401",
                    HttpStatusCode.Unauthorized
                );
            });

        var services = new ServiceCollection();
        services.AddSingleton(sender);
        using var sp = services.BuildServiceProvider();

        var worker = new EmailQueueWorker(
            Substitute.For<IEmailQueue>(),
            sp,
            Substitute.For<ILogger<EmailQueueWorker>>(),
            delayAsync: (_, _) => Task.CompletedTask
        );

        await worker.ProcessEmailAsync(
            new EmailMessage("transient@ahly.com", "Hi", "<p>Body</p>"),
            CancellationToken.None
        );
        await worker.ProcessEmailAsync(
            new EmailMessage("perm@ahly.com", "Hi", "<p>Body</p>"),
            CancellationToken.None
        );

        transientAttempts.Should().Be(3);
        permanentAttempts.Should().Be(1);
    }
}
