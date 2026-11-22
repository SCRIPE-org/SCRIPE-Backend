using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Hubs;

/// <summary>
/// Exercises authorization at the mapped SignalR endpoint, rather than calling hub methods
/// directly and bypassing ASP.NET Core's connection authorization pipeline.
/// </summary>
public sealed class AuditHubConnectionAuthorizationTests
{
    [Fact]
    public async Task Negotiate_RejectsAnonymousConnectionAndAllowsAuthenticatedPrincipal()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder
            .Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = HeaderAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = HeaderAuthenticationHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(
                HeaderAuthenticationHandler.SchemeName,
                _ => { }
            );
        builder.Services.AddAuthorization();
        builder.Services.AddSignalR();

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<AuditHub>("/hubs/audit");
        await app.StartAsync();

        using var client = app.GetTestClient();
        using var anonymousResponse = await client.PostAsync(
            "/hubs/audit/negotiate?negotiateVersion=1",
            content: null
        );

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var authenticatedRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "/hubs/audit/negotiate?negotiateVersion=1"
        );
        authenticatedRequest.Headers.Add(
            HeaderAuthenticationHandler.PrincipalHeader,
            "authenticated"
        );

        using var authenticatedResponse = await client.SendAsync(authenticatedRequest);

        Assert.Equal(HttpStatusCode.OK, authenticatedResponse.StatusCode);
    }

    private sealed class HeaderAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "AuditHubTest";
        public const string PrincipalHeader = "X-Test-Principal";

        public HeaderAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder
        )
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (
                !Request.Headers.TryGetValue(PrincipalHeader, out var principal)
                || principal != "authenticated"
            )
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "test-admin")],
                SchemeName
            );
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
