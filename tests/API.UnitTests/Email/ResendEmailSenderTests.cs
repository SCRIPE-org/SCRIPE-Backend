using System.Net;
using System.Text.Json;
using AstraFlow.Assertions;
using Communication.Infrastructure.Services;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Core.Domain.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Email;

/// <summary>
/// Unit and regression tests for <see cref="ResendEmailSender"/> covering payload formatting,
/// CR/LF sanitization, and environment-gated Development email fallback OTP logging.
/// </summary>
public sealed class ResendEmailSenderTests
{
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private sealed class MockHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> handler
    ) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string? Body)> Captured { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            string? body = null;
            if (request.Content != null)
            {
                body = await request.Content.ReadAsStringAsync(cancellationToken);
            }
            Captured.Add((request, body));
            return handler(request);
        }
    }

    private static (ResendEmailSender Sender, MockHttpMessageHandler Handler) CreateSender(
        EmailSettings? settings = null,
        HttpResponseMessage? responseToReturn = null
    )
    {
        var handler = new MockHttpMessageHandler(req =>
        {
            return responseToReturn
                ?? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":\"msg_123\"}"),
                };
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.resend.com") };

        var emailSettings =
            settings
            ?? new EmailSettings
            {
                Provider = "Resend",
                Mode = "Prod",
                FromEmail = "support@mail.scripe.org",
                FromName = "SCRIPE",
                Resend = new ResendSettings
                {
                    ApiKey = "re_test_key_12345",
                    ApiUrl = "https://api.resend.com",
                },
                Senders = new Dictionary<string, EmailSenderProfile>
                {
                    ["Auth"] = new()
                    {
                        FromEmail = "noreply@mail.scripe.org",
                        FromName = "SCRIPE Security",
                    },
                    ["Billing"] = new()
                    {
                        FromEmail = "billing@mail.scripe.org",
                        FromName = "SCRIPE Billing",
                    },
                },
            };

        var tenancySettings = new TenancySettings { FrontendBaseUrl = "https://admin.scripe.org" };

        var templateService = new ScripeEmailTemplateService();

        var sender = new ResendEmailSender(
            client,
            Options.Create(emailSettings),
            Options.Create(tenancySettings),
            templateService,
            NullLogger<ResendEmailSender>.Instance
        );

        return (sender, handler);
    }

    [Fact]
    public async Task SendEmailAsync_DispatchesExpectedAuthorizationAndJsonPayload()
    {
        // Arrange
        var (sender, handler) = CreateSender();

        // Act
        await sender.SendEmailAsync("user@example.com", "Welcome", "<p>Hello World</p>");

        // Assert
        handler.Captured.Should().HaveCount(1);
        var (req, body) = handler.Captured[0];
        req.Method.Should().Be(HttpMethod.Post);
        req.RequestUri!.ToString().Should().Be("https://api.resend.com/emails");
        req.Headers.Authorization!.Scheme.Should().Be("Bearer");
        req.Headers.Authorization.Parameter.Should().Be("re_test_key_12345");

        body.Should().NotBeNull();
        using var doc = JsonDocument.Parse(body!);
        var root = doc.RootElement;

        root.GetProperty("from").GetString().Should().Be("SCRIPE <support@mail.scripe.org>");
        root.GetProperty("to")[0].GetString().Should().Be("user@example.com");
        root.GetProperty("subject").GetString().Should().Be("Welcome");
        root.GetProperty("html").GetString().Should().Be("<p>Hello World</p>");
        root.GetProperty("text").GetString().Should().Be("Hello World");
    }

    [Fact]
    public async Task ForRole_OverridesFromAddressAndSuppressesUnsubscribeHeaders()
    {
        // Arrange
        var (baseSender, handler) = CreateSender();
        var authSender = baseSender.ForRole(EmailSenderRole.Auth);

        // Act
        await authSender.SendEmailAsync("user@example.com", "Your OTP", "<p>Code: 123456</p>");

        // Assert
        handler.Captured.Should().HaveCount(1);
        var (_, body) = handler.Captured[0];
        body.Should().NotBeNull();
        using var doc = JsonDocument.Parse(body!);
        var root = doc.RootElement;

        root.GetProperty("from")
            .GetString()
            .Should()
            .Be("SCRIPE Security <noreply@mail.scripe.org>");

        // Auth emails must never include List-Unsubscribe headers
        var headers = root.GetProperty("headers");
        headers.TryGetProperty("List-Unsubscribe", out _).Should().BeFalse();
    }

    [Fact]
    public async Task SendEmailAsync_WithAttachments_EncodesContentToBase64()
    {
        // Arrange
        var (sender, handler) = CreateSender();
        var attachments = new[]
        {
            new EmailAttachment("test.txt", "Sample Data"u8.ToArray(), "text/plain"),
        };

        // Act
        await sender.SendEmailAsync(
            "user@example.com",
            "Receipt",
            "<p>Your receipt</p>",
            cc: null,
            bcc: null,
            attachments: attachments
        );

        // Assert
        handler.Captured.Should().HaveCount(1);
        var (_, body) = handler.Captured[0];
        body.Should().NotBeNull();
        using var doc = JsonDocument.Parse(body!);
        var root = doc.RootElement;

        var atts = root.GetProperty("attachments");
        atts.GetArrayLength().Should().Be(1);
        atts[0].GetProperty("filename").GetString().Should().Be("test.txt");
        atts[0]
            .GetProperty("content")
            .GetString()
            .Should()
            .Be(Convert.ToBase64String("Sample Data"u8.ToArray()));
    }

    [Fact]
    public async Task SendEmailAsync_FallsBackToPass_WhenResendApiKeyIsNullAndPassStartsWithRe()
    {
        // Arrange
        var settings = new EmailSettings
        {
            Provider = "Resend",
            Mode = "Prod",
            FromEmail = "support@mail.scripe.org",
            FromName = "SCRIPE",
            Pass = "re_pass_fallback_test",
            Resend = new ResendSettings { ApiKey = null, ApiUrl = "https://api.resend.com" },
        };

        var (sender, handler) = CreateSender(settings);

        // Act
        await sender.SendEmailAsync("user@example.com", "Test Fallback", "<p>Content</p>");

        // Assert
        handler.Captured.Should().HaveCount(1);
        var (req, _) = handler.Captured[0];
        req.Headers.Authorization!.Scheme.Should().Be("Bearer");
        req.Headers.Authorization.Parameter.Should().Be("re_pass_fallback_test");
    }

    [Fact]
    public async Task SendEmailAsync_On401Unauthorized_FallsBackInDevelopment_AndThrowsPermanentDeliveryExceptionInProduction()
    {
        var unauthorizedResponse = () =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    "{\"message\":\"API key is invalid\",\"statusCode\":401}"
                ),
            };

        var devHandler = new MockHttpMessageHandler(_ => unauthorizedResponse());
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var devSender = new ResendEmailSender(
            new HttpClient(devHandler) { BaseAddress = new Uri("https://api.resend.com") },
            Options.Create(
                new EmailSettings
                {
                    Provider = "Resend",
                    Mode = "Prod",
                    FromEmail = "support@mail.scripe.org",
                    FromName = "SCRIPE",
                    Resend = new ResendSettings { ApiKey = "re_test_key_12345" },
                }
            ),
            Options.Create(new TenancySettings { FrontendBaseUrl = "https://admin.scripe.org" }),
            new ScripeEmailTemplateService(),
            NullLogger<ResendEmailSender>.Instance,
            devEnv
        );

        await devSender.SendEmailAsync("admin-seif@scripe.org", "Passkey Saved", "<p>Enrolled</p>");
        Assert.Single(devHandler.Captured);

        var (prodSender, _) = CreateSender(responseToReturn: unauthorizedResponse());
        var ex = await Assert.ThrowsAsync<PermanentEmailDeliveryException>(() =>
            prodSender.SendEmailAsync("admin-seif@scripe.org", "Passkey Saved", "<p>Enrolled</p>")
        );
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.False(ex.IsTransient);
        Assert.True(ex.IsConfigurationError);
    }

    [Fact]
    public async Task SendEmailAsync_SanitizesCrLfInSubjectFromNameAndRecipients()
    {
        var settings = new EmailSettings
        {
            Provider = "Resend",
            Mode = "Prod",
            FromEmail = "support@mail.scripe.org\r\n",
            FromName = "SCRIPE\r\nBcc: spoof@evil.example",
            Resend = new ResendSettings
            {
                ApiKey = "re_test_key_12345",
                ApiUrl = "https://api.resend.com",
            },
        };

        var (sender, handler) = CreateSender(settings);

        await sender.SendEmailAsync(
            "prospect@example.com\r\n",
            "Request - Evil\r\nBcc: injected@evil.example",
            "<p>Hello</p>",
            cc: ["cc@example.com\r\n"],
            bcc: ["bcc@example.com\n"]
        );

        handler.Captured.Should().HaveCount(1);
        var (_, body) = handler.Captured[0];
        body.Should().NotBeNull();
        using var doc = JsonDocument.Parse(body!);
        var root = doc.RootElement;

        var fromValue = root.GetProperty("from").GetString()!;
        fromValue.Should().NotContain("\r");
        fromValue.Should().NotContain("\n");
        fromValue.Should().Be("SCRIPE Bcc: spoof@evil.example <support@mail.scripe.org>");

        var toValue = root.GetProperty("to")[0].GetString()!;
        toValue.Should().Be("prospect@example.com");

        var subjectValue = root.GetProperty("subject").GetString()!;
        subjectValue.Should().NotContain("\r");
        subjectValue.Should().NotContain("\n");
        subjectValue.Should().Be("Request - Evil Bcc: injected@evil.example");

        root.GetProperty("cc")[0].GetString().Should().Be("cc@example.com");
        root.GetProperty("bcc")[0].GetString().Should().Be("bcc@example.com");
    }

    /// <summary>
    /// Ensures <see cref="ResendEmailSender.SendTemplatedEmailAsync"/> redacts verification codes
    /// and reset secrets on HTTP 401 fallback in Development (while sanitizing CR/LF) and throws
    /// cleanly without leaking credentials outside Development.
    /// </summary>
    /// <returns>A task representing the asynchronous regression verification.</returns>
    [Fact]
    public async Task SendTemplatedEmailAsync_On401Unauthorized_RedactsVerificationCodeInDevelopment_AndNeverLogsSecretsInProduction()
    {
        static HttpResponseMessage BuildUnauthorizedResponse() =>
            new(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    "{\"message\":\"API key is invalid\",\"statusCode\":401}"
                ),
            };

        var devLogger = new CapturingLogger<ResendEmailSender>();
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var devHandler = new MockHttpMessageHandler(_ => BuildUnauthorizedResponse());
        var devSender = new ResendEmailSender(
            new HttpClient(devHandler) { BaseAddress = new Uri("https://api.resend.com") },
            Options.Create(
                new EmailSettings
                {
                    Provider = "Resend",
                    Mode = "Prod",
                    FromEmail = "support@mail.scripe.org",
                    FromName = "SCRIPE",
                    Resend = new ResendSettings { ApiKey = "re_test_key_12345" },
                }
            ),
            Options.Create(new TenancySettings { FrontendBaseUrl = "https://admin.scripe.org" }),
            new ScripeEmailTemplateService(),
            devLogger,
            devEnv
        );

        await devSender.SendTemplatedEmailAsync(
            "admin-seif@scripe.org\r\n",
            "EmailVerification",
            new Dictionary<string, string>
            {
                ["UserName"] = "Seif",
                ["Code"] = "482913\r\nInjectedHeader: evil",
            }
        );

        var fallbackEntry = devLogger
            .Entries.Should()
            .ContainSingle(e =>
                e.Level == LogLevel.Warning
                && e.Message.Contains("[DEV EMAIL FALLBACK]", StringComparison.Ordinal)
            )
            .Subject;
        fallbackEntry.Message.Should().Contain("Credential: [REDACTED]");
        fallbackEntry.Message.Should().NotContain("482913");
        fallbackEntry.Message.Should().NotContain("InjectedHeader");
        fallbackEntry.Message.Should().NotContain("\r");
        fallbackEntry.Message.Should().NotContain("\n");
        devLogger
            .Entries.Should()
            .OnlyContain(e => !e.Message.Contains('\r') && !e.Message.Contains('\n'));

        var prodLogger = new CapturingLogger<ResendEmailSender>();
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var prodHandler = new MockHttpMessageHandler(_ => BuildUnauthorizedResponse());
        var prodSender = new ResendEmailSender(
            new HttpClient(prodHandler) { BaseAddress = new Uri("https://api.resend.com") },
            Options.Create(
                new EmailSettings
                {
                    Provider = "Resend",
                    Mode = "Prod",
                    FromEmail = "support@mail.scripe.org",
                    FromName = "SCRIPE",
                    Resend = new ResendSettings { ApiKey = "re_test_key_12345" },
                }
            ),
            Options.Create(new TenancySettings { FrontendBaseUrl = "https://admin.scripe.org" }),
            new ScripeEmailTemplateService(),
            prodLogger,
            prodEnv
        );

        var ex = await Assert.ThrowsAsync<PermanentEmailDeliveryException>(() =>
            prodSender.SendTemplatedEmailAsync(
                "admin-seif@scripe.org",
                "EmailVerification",
                new Dictionary<string, string> { ["UserName"] = "Seif", ["Code"] = "482913" }
            )
        );
        ex.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        prodLogger
            .Entries.Should()
            .NotContain(e =>
                e.Message.Contains("[DEV EMAIL FALLBACK]", StringComparison.Ordinal)
                || e.Message.Contains("Verification Code", StringComparison.Ordinal)
                || e.Message.Contains("482913", StringComparison.Ordinal)
            );
    }

    [Fact]
    public void DevEmailSender_SendTemplatedEmailAsync_RedactsCodesAndResetLinks()
    {
        var logger = new CapturingLogger<DevEmailSender>();
        var sender = new DevEmailSender(logger);

        sender.SendTemplatedEmailAsync(
            "admin@scripe.org\r\n",
            "PasswordResetMagicLink",
            new Dictionary<string, string>
            {
                ["ResetLink"] = "https://portal.scripe.org/reset-password#token=super-secret-token",
                ["Code"] = "654321",
            }
        );

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Message.Should().Contain("Credential: [REDACTED]");
        entry.Message.Should().NotContain("super-secret-token");
        entry.Message.Should().NotContain("654321");
        entry.Message.Should().NotContain("\r");
        entry.Message.Should().NotContain("\n");
    }
}
