using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using AstraFlow.Assertions;
using Communication.Infrastructure.Services;
using Communication.Infrastructure.Settings;
using Core.Application.Emails;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Observability;
using CRM.Domain.Entities;
using CustomFields.Domain.Entities;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Application.Tests.Security;

/// <summary>
/// Regression tests verifying entity <see cref="AuditRedactedAttribute"/> coverage on secrets and PII,
/// OpenTelemetry HTTP URL query/fragment redaction, authenticated-only tenant span tagging,
/// PII log masking, and per-request authorization header isolation in <see cref="TwilioSmsSender"/>.
/// </summary>
public sealed class AuditRedactionAndTelemetryPrivacyTests
{
    [Theory]
    [InlineData(typeof(WebhookSubscription), nameof(WebhookSubscription.Secret))]
    [InlineData(typeof(WebhookSubscription), nameof(WebhookSubscription.PreviousSecret))]
    [InlineData(typeof(SentEmailLog), nameof(SentEmailLog.To))]
    [InlineData(typeof(SentEmailLog), nameof(SentEmailLog.Body))]
    [InlineData(typeof(SentEmailLog), nameof(SentEmailLog.ErrorMessage))]
    [InlineData(typeof(SentEmailLog), nameof(SentEmailLog.Cc))]
    [InlineData(typeof(SentEmailLog), nameof(SentEmailLog.Bcc))]
    [InlineData(typeof(SignupSession), nameof(SignupSession.Ref))]
    [InlineData(typeof(SignupSession), nameof(SignupSession.Email))]
    [InlineData(typeof(SignupSession), nameof(SignupSession.ActiveCheckoutSessionId))]
    [InlineData(typeof(WebAuthnChallenge), nameof(WebAuthnChallenge.Challenge))]
    [InlineData(typeof(WebAuthnChallenge), nameof(WebAuthnChallenge.ChallengeToken))]
    [InlineData(typeof(WebAuthnChallenge), nameof(WebAuthnChallenge.OptionsJson))]
    [InlineData(typeof(CustomFieldValue), nameof(CustomFieldValue.ValueText))]
    [InlineData(typeof(CustomFieldValue), nameof(CustomFieldValue.ValueNumber))]
    [InlineData(typeof(CustomFieldValue), nameof(CustomFieldValue.ValueDate))]
    [InlineData(typeof(CustomFieldValue), nameof(CustomFieldValue.ValueDateOnly))]
    [InlineData(typeof(CustomFieldValue), nameof(CustomFieldValue.ValueLongText))]
    [InlineData(typeof(EntityFieldValue), nameof(EntityFieldValue.ValueText))]
    [InlineData(typeof(EntityFieldValue), nameof(EntityFieldValue.ValueNumber))]
    [InlineData(typeof(EntityFieldValue), nameof(EntityFieldValue.ValueDate))]
    [InlineData(typeof(EntityFieldValue), nameof(EntityFieldValue.ValueDateOnly))]
    [InlineData(typeof(EntityFieldValue), nameof(EntityFieldValue.ValueLongText))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.FirstName))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.LastName))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.ContactName))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.SubmissionContactName))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.Email))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.SubmissionEmail))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.Phone))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.SubmissionPhone))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.Notes))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.SubmissionMessage))]
    [InlineData(typeof(CrmLead), nameof(CrmLead.QualificationNotes))]
    public void SensitiveEntityProperty_MustDeclareAuditRedactedAttribute(
        Type entityType,
        string propertyName
    )
    {
        var prop = entityType.GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
        );
        prop.Should().NotBeNull();
        prop!.GetCustomAttribute<AuditRedactedAttribute>().Should().NotBeNull();
    }

    [Fact]
    public void SpanUrlQueryRedactionProcessor_StripsTokensFromUrlTagsAndClearsUrlQuery()
    {
        using var source = new ActivitySource("SCRIPE.Tests.UrlRedaction");
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == "SCRIPE.Tests.UrlRedaction",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        using var activity = source.StartActivity("GET outbound")!;
        activity.SetTag(
            "url.full",
            "https://graph.facebook.com/debug_token?input_token=user-jwt&access_token=app|secret"
        );
        activity.SetTag("http.url", "https://oauth2.googleapis.com/tokeninfo?id_token=eyJhbGci");
        activity.SetTag("http.target", "/api/v1/auth/verify-email?token=raw-magic#frag");
        activity.SetTag("url.query", "?token=raw-magic");

        var processor = new SpanUrlQueryRedactionProcessor();
        processor.OnEnd(activity);

        activity.GetTagItem("url.full").Should().Be("https://graph.facebook.com/debug_token");
        activity.GetTagItem("http.url").Should().Be("https://oauth2.googleapis.com/tokeninfo");
        activity.GetTagItem("http.target").Should().Be("/api/v1/auth/verify-email");
        activity.GetTagItem("url.query").Should().BeNull();
    }

    [Fact]
    public async Task ObservabilityMiddleware_IgnoresSpoofedTenantHeader_AndReadsLowercaseTenantIdClaim()
    {
        using var source = new ActivitySource("SCRIPE.Tests.ObsMiddleware");
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == "SCRIPE.Tests.ObsMiddleware",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        var middleware = new ObservabilityMiddleware(_ => Task.CompletedTask);

        // 1. Unauthenticated request with spoofed X-Tenant-ID must NOT tag scripe.tenant_id
        using (var anonSpan = source.StartActivity("anon")!)
        {
            var anonContext = new DefaultHttpContext();
            anonContext.Request.Headers["X-Tenant-ID"] = "spoofed-tenant-guid";
            await middleware.InvokeAsync(anonContext);
            anonSpan.GetTagItem("scripe.tenant_id").Should().BeNull();
        }

        // 2. Authenticated principal with canonical lowercase "tenantId" claim tags scripe.tenant_id
        using (var authSpan = source.StartActivity("auth")!)
        {
            var authContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(
                        [new Claim("sub", "u-1"), new Claim("tenantId", "tenant-verified-42")],
                        "Bearer"
                    )
                ),
            };
            authContext.Request.Headers["X-Tenant-ID"] = "spoofed-other-tenant";
            await middleware.InvokeAsync(authContext);
            authSpan.GetTagItem("scripe.tenant_id").Should().Be("tenant-verified-42");
        }
    }

    [Fact]
    public void LogPiiMasker_MasksEmailsAndPhones_AndDropsInjectedControlLines()
    {
        var maskedEmail = LogPiiMasker.MaskEmail("founder@club.example\r\nForged: line");
        maskedEmail.Should().Be("f***@club.exampleForged:line");
        maskedEmail.Should().NotContain("founder");
        maskedEmail.Should().NotContain("\r");
        maskedEmail.Should().NotContain("\n");

        var maskedPhone = LogPiiMasker.MaskPhone("+201012345678\r\nForgedLogLine: admin");
        maskedPhone.Should().Be("+20***78");
        maskedPhone.Should().NotContain("123456");
        maskedPhone.Should().NotContain("ForgedLogLine");
    }

    [Fact]
    public async Task TwilioSmsSender_UsesPerRequestAuthHeader_WithoutMutatingSharedHttpClient()
    {
        string? capturedRequestAuthScheme = null;
        var handler = new RecordingHandler(req =>
        {
            capturedRequestAuthScheme = req.Headers.Authorization?.Scheme;
            return new HttpResponseMessage(HttpStatusCode.Created);
        });
        using var httpClient = new HttpClient(handler);
        var sender = new TwilioSmsSender(
            httpClient,
            Microsoft.Extensions.Options.Options.Create(
                new SmsSettings
                {
                    AccountSid = "AC00000000000000000000000000000000",
                    AuthToken = "twilio-unit-test-placeholder",
                    FromNumber = "+15005550006",
                }
            ),
            NullLogger<TwilioSmsSender>.Instance
        );

        await sender.SendSmsAsync("+201099887766", "Test OTP");

        capturedRequestAuthScheme.Should().Be("Basic");
        httpClient.DefaultRequestHeaders.Authorization.Should().BeNull();
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
