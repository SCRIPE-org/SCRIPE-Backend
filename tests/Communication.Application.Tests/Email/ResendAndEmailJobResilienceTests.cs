using System.Net;
using System.Reflection;
using System.Text;
using Communication.Infrastructure;
using Communication.Infrastructure.Services;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Services;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Communication.Application.Tests.Email;

/// <summary>
/// Regression tests verifying Resend provider resilience, Development fallbacks,
/// DI safety guards, and Hangfire <see cref="EmailJobProcessor"/> exception handling.
/// </summary>
public sealed class ResendAndEmailJobResilienceTests
{
    private static ResendEmailSender CreateSender(
        HttpMessageHandler httpHandler,
        string environmentName,
        string mode = "Prod",
        string? apiKey = "re_unit_test_secret_key_9876543210",
        Dictionary<string, EmailSenderProfile>? roleSenders = null
    )
    {
        var httpClient = new HttpClient(httpHandler)
        {
            BaseAddress = new Uri("https://api.resend.com"),
        };

        var settings = new EmailSettings
        {
            Provider = "Resend",
            Mode = mode,
            FromEmail = "noreply@mail.scripe.org",
            FromName = "SCRIPE",
            Resend = new ResendSettings { ApiKey = apiKey, ApiUrl = "https://api.resend.com" },
            Senders = roleSenders ?? new Dictionary<string, EmailSenderProfile>(),
        };

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(environmentName);

        return new ResendEmailSender(
            httpClient,
            OptionsFactory.Create(settings),
            OptionsFactory.Create(new TenancySettings()),
            new ScripeEmailTemplateService(),
            Substitute.For<ILogger<ResendEmailSender>>(),
            hostEnv
        );
    }

    [Fact]
    public async Task ResendEmailSender_Development_WithMissingOrPlaceholderKey_SkipsHttpAndDoesNotThrow()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Unauthorized
        ));

        var missingKeySender = CreateSender(
            handler,
            Environments.Development,
            mode: "Prod",
            apiKey: ""
        );
        var placeholderKeySender = CreateSender(
            handler,
            Environments.Development,
            mode: "Prod",
            apiKey: "re_test_placeholder"
        );

        await missingKeySender.SendEmailAsync(
            "admin-seif@scripe.org",
            "Passkey Added",
            "<p>Enrolled</p>"
        );
        await placeholderKeySender.SendEmailAsync(
            "admin-seif@scripe.org",
            "Passkey Added",
            "<p>Enrolled</p>"
        );

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ResendEmailSender_Development_On401Unauthorized_AbsorbsRejectionWithoutCrashing()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Unauthorized
        )
        {
            Content = new StringContent(
                "{\"message\":\"API key is invalid\",\"name\":\"validation_error\",\"statusCode\":401}",
                Encoding.UTF8,
                "application/json"
            ),
        });

        var sender = CreateSender(
            handler,
            Environments.Development,
            mode: "Prod",
            apiKey: "re_invalid_but_live_shaped_key_12345"
        );

        await sender
            .ForRole(EmailSenderRole.Security)
            .SendEmailAsync("admin-seif@scripe.org", "Passkey Enrolled", "<p>Passkey enrolled</p>");

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ResendEmailSender_Development_OnHttpTransportException_FallsBackWithoutCrashing()
    {
        var handler = new RecordingHttpHandler(_ =>
            throw new HttpRequestException("Simulated DNS failure")
        );

        var sender = CreateSender(
            handler,
            Environments.Development,
            mode: "Prod",
            apiKey: "re_valid_shape_key_for_dev_network_error"
        );

        await sender.SendEmailAsync("admin-seif@scripe.org", "Security Alert", "<p>Body</p>");

        Assert.Single(handler.Requests);
    }

    [Fact]
    public void ResendEmailSender_Production_WithMissingOrPlaceholderKey_FailsClosedInConstructor()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        Assert.Throws<InvalidOperationException>(() =>
            CreateSender(handler, Environments.Production, mode: "Prod", apiKey: "")
        );
        Assert.Throws<InvalidOperationException>(() =>
            CreateSender(
                handler,
                Environments.Production,
                mode: "Prod",
                apiKey: "YOUR_RESEND_API_KEY"
            )
        );
    }

    [Fact]
    public async Task ResendEmailSender_Production_On401Unauthorized_ThrowsPermanentEmailDeliveryException()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Unauthorized
        )
        {
            Content = new StringContent(
                "{\"message\":\"API key is invalid\",\"statusCode\":401}",
                Encoding.UTF8,
                "application/json"
            ),
        });

        var sender = CreateSender(handler, Environments.Production, mode: "Prod");

        var ex = await Assert.ThrowsAsync<PermanentEmailDeliveryException>(() =>
            sender.SendEmailAsync("admin@scripe.org", "Subject", "<p>Body</p>")
        );

        Assert.Equal("Resend", ex.Provider);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.False(ex.IsTransient);
        Assert.True(ex.IsConfigurationError);
        Assert.Contains("API key is invalid", ex.ProviderErrorBody);
    }

    [Fact]
    public async Task ResendEmailSender_Production_On503OrTransportError_ThrowsTransientEmailDeliveryException()
    {
        var outageHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(
            HttpStatusCode.ServiceUnavailable
        )
        {
            Content = new StringContent("Service unavailable", Encoding.UTF8, "text/plain"),
        });
        var outageSender = CreateSender(outageHandler, Environments.Production, mode: "Prod");

        var outageEx = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            outageSender.SendEmailAsync("admin@scripe.org", "Subject", "<p>Body</p>")
        );
        Assert.IsNotType<PermanentEmailDeliveryException>(outageEx);
        Assert.True(outageEx.IsTransient);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, outageEx.StatusCode);

        var networkHandler = new RecordingHttpHandler(_ =>
            throw new HttpRequestException("Connection reset")
        );
        var networkSender = CreateSender(networkHandler, Environments.Production, mode: "Prod");

        var networkEx = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            networkSender.SendEmailAsync("admin@scripe.org", "Subject", "<p>Body</p>")
        );
        Assert.IsNotType<PermanentEmailDeliveryException>(networkEx);
        Assert.True(networkEx.IsTransient);
    }

    [Fact]
    public async Task ResendEmailSender_Production_On200Ok_SendsBearerHeaderAndRoleFromProfile()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var sender = CreateSender(
            handler,
            Environments.Production,
            mode: "Prod",
            apiKey: "re_real_prod_token_123456",
            roleSenders: new Dictionary<string, EmailSenderProfile>
            {
                ["Auth"] = new EmailSenderProfile
                {
                    FromEmail = "auth@mail.scripe.org",
                    FromName = "SCRIPE Security",
                },
            }
        );

        await sender
            .ForRole(EmailSenderRole.Auth)
            .SendEmailAsync("admin@scripe.org", "Verify", "<p>Code: 123456</p>");

        var captured = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", captured.AuthorizationScheme);
        Assert.Equal("re_real_prod_token_123456", captured.AuthorizationParameter);
        Assert.Contains("SCRIPE Security", captured.Body);
        Assert.Contains("auth@mail.scripe.org", captured.Body);
        Assert.Contains("admin@scripe.org", captured.Body);
    }

    [Theory]
    [InlineData("Dev", "Resend", "re_invalid_key", "Production", typeof(DevEmailSender))]
    [InlineData("Prod", "Resend", "", "Development", typeof(DevEmailSender))]
    [InlineData("Prod", "Resend", "re_test_placeholder", "Development", typeof(DevEmailSender))]
    [InlineData(
        "Prod",
        "Resend",
        "re_live_production_key_value",
        "Production",
        typeof(ResendEmailSender)
    )]
    public void AddCommunicationModule_ResolvesExpectedEmailSenderForModeEnvironmentAndKey(
        string mode,
        string provider,
        string apiKey,
        string environmentName,
        Type expectedSenderType
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Email:Mode"] = mode,
                    ["Email:Provider"] = provider,
                    ["Email:Resend:ApiKey"] = apiKey,
                    ["Email:FromEmail"] = "noreply@mail.scripe.org",
                    ["Email:FromName"] = "SCRIPE",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.Configure<TenancySettings>(_ => { });

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(environmentName);

        services.AddCommunicationModule(config, hostEnv);

        using var providerScope = services.BuildServiceProvider().CreateScope();
        var resolved = providerScope.ServiceProvider.GetRequiredService<IEmailSender>();

        Assert.IsType(expectedSenderType, resolved);
    }

    [Fact]
    public async Task EmailJobProcessor_Development_AbsorbsPasskeyNotificationResend401Rejection()
    {
        var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Unauthorized
        )
        {
            Content = new StringContent(
                "{\"message\":\"API key is invalid\",\"name\":\"validation_error\",\"statusCode\":401}",
                Encoding.UTF8,
                "application/json"
            ),
        });
        var sender = CreateSender(
            handler,
            Environments.Development,
            mode: "Prod",
            apiKey: "re_stale_dev_key_from_dotenv"
        );

        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var processor = new EmailJobProcessor(
            sender,
            Substitute.For<ISentEmailLogRepository>(),
            Substitute.For<IFileService>(),
            Substitute.For<ILogger<EmailJobProcessor>>(),
            devEnv
        );

        await processor.SendEmailAsync(
            "admin-seif@scripe.org",
            "Security Alert: New Passkey Added",
            "<p>A new passkey was enrolled.</p>",
            EmailSenderRole.Security
        );

        // Also ensure unexpected sender failures in Development do not unwind Hangfire worker threads.
        var faultySender = Substitute.For<IEmailSender>();
        faultySender.ForRole(Arg.Any<EmailSenderRole>()).Returns(faultySender);
        faultySender
            .SendTemplatedEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IDictionary<string, string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task>(_ =>
                throw new HttpRequestException("Simulated unhandled provider failure")
            );

        var resilientProcessor = new EmailJobProcessor(
            faultySender,
            Substitute.For<ISentEmailLogRepository>(),
            Substitute.For<IFileService>(),
            Substitute.For<ILogger<EmailJobProcessor>>(),
            devEnv
        );

        await resilientProcessor.SendTemplatedEmailAsync(
            "admin-seif@scripe.org",
            "EmailVerification",
            new Dictionary<string, string> { ["Code"] = "123456" },
            EmailSenderRole.Auth
        );
    }

    [Fact]
    public async Task EmailJobProcessor_Production_RethrowsTypedFailures_AndConfiguresExceptOnPermanentFailure()
    {
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var sender = Substitute.For<IEmailSender>();
        sender.ForRole(Arg.Any<EmailSenderRole>()).Returns(sender);
        sender
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task>(_ =>
                throw new PermanentEmailDeliveryException(
                    "Resend",
                    "API key is invalid",
                    HttpStatusCode.Unauthorized,
                    isConfigurationError: true
                )
            );

        var processor = new EmailJobProcessor(
            sender,
            Substitute.For<ISentEmailLogRepository>(),
            Substitute.For<IFileService>(),
            Substitute.For<ILogger<EmailJobProcessor>>(),
            prodEnv
        );

        await Assert.ThrowsAsync<PermanentEmailDeliveryException>(() =>
            processor.SendEmailAsync(
                "admin@scripe.org",
                "Subject",
                "<p>Body</p>",
                EmailSenderRole.Security
            )
        );

        foreach (
            var methodName in new[]
            {
                nameof(EmailJobProcessor.SendEmailAsync),
                nameof(EmailJobProcessor.SendTemplatedEmailAsync),
            }
        )
        {
            var method = typeof(EmailJobProcessor).GetMethod(methodName);
            Assert.NotNull(method);
            var retryAttr = method!.GetCustomAttribute<AutomaticRetryAttribute>();
            Assert.NotNull(retryAttr);
            Assert.Equal(3, retryAttr!.Attempts);
            Assert.NotNull(retryAttr.ExceptOn);
            Assert.Contains(typeof(PermanentEmailDeliveryException), retryAttr.ExceptOn!);
        }
    }

    [Fact]
    public async Task EmailJobProcessor_ProcessPendingEmailsAsync_BoundsErrorMessageLengthOnFailure()
    {
        var pendingLog = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            To = "admin@scripe.org",
            Subject = "Deferred Security Notice",
            Body = "<p>Body</p>",
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = DateTime.UtcNow.AddMinutes(-1),
            SenderRole = EmailSenderRole.Ops,
        };

        var logRepo = Substitute.For<ISentEmailLogRepository>();
        logRepo
            .GetPendingEmailsDueAsync(
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([pendingLog]);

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
            .Returns<Task>(_ => throw new Exception(new string('X', 3000)));

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var processor = new EmailJobProcessor(
            sender,
            logRepo,
            Substitute.For<IFileService>(),
            Substitute.For<ILogger<EmailJobProcessor>>(),
            prodEnv
        );

        await processor.ProcessPendingEmailsAsync(CancellationToken.None);

        Assert.Equal(EmailDeliveryStatus.Failed, pendingLog.Status);
        Assert.NotNull(pendingLog.ErrorMessage);
        Assert.InRange(pendingLog.ErrorMessage!.Length, 1, 2000);
        await logRepo.Received(1).UpdateAsync(pendingLog, Arg.Any<CancellationToken>());
        await logRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private sealed record CapturedHttpRequest(
        string? AuthorizationScheme,
        string? AuthorizationParameter,
        string Body
    );

    private sealed class RecordingHttpHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        public List<CapturedHttpRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(
                new CapturedHttpRequest(
                    request.Headers.Authorization?.Scheme,
                    request.Headers.Authorization?.Parameter,
                    body
                )
            );

            return responder(request);
        }
    }
}
