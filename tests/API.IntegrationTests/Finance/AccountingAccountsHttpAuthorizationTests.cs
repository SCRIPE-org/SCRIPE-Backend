using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using API.Controllers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.IntegrationTests.Finance;

/// <summary>
/// Exercises MVC binding and the production permission policy with test authentication and a
/// substituted sender. The disabled controller is registered only in this in-memory test host.
/// </summary>
public sealed class AccountingAccountsHttpAuthorizationTests
{
    [Fact]
    public async Task ListRequiresAuthenticationAndTheSpecificViewPermission()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetAccountingAccountsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PagedResult<AccountingAccountListResponse>([], 0, 1, 20)));
        var cache = Substitute.For<IAdminPermissionCache>();
        cache.GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "finance.accounts.view" }));
        cache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>()));

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(sender);
        builder.Services.AddSingleton(cache);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAuthentication(HeaderAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(HeaderAuthenticationHandler.SchemeName, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("per-user", limiter =>
        {
            limiter.PermitLimit = 100;
            limiter.Window = TimeSpan.FromMinutes(1);
        }));
        builder.Services.AddControllers().AddApplicationPart(typeof(AccountingAccountsController).Assembly)
            .ConfigureApplicationPartManager(manager =>
            {
                foreach (var provider in manager.FeatureProviders.OfType<ControllerFeatureProvider>().ToArray())
                    manager.FeatureProviders.Remove(provider);
                manager.FeatureProviders.Add(new AccountingOnlyControllerProvider());
            });
        builder.Services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
        }).AddMvc();
        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();
        const string route = "/api/v1/finance/accounts?legalEntityId=legal-token&pageSize=500&accountType=1&rootsOnly=true";

        using var anonymous = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Empty(sender.ReceivedCalls());
        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, route);
        allowedRequest.Headers.Add("X-Finance-Test-Auth", "true");
        using var allowed = await client.SendAsync(allowedRequest);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        await sender.Received(1).Send(Arg.Is<GetAccountingAccountsQuery>(q =>
            q.LegalEntityId == "legal-token" && q.PageSize == 100 && q.AccountType == 1 && q.RootsOnly),
            Arg.Any<CancellationToken>());

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/finance/accounts") { Content = JsonContent.Create(new { }) };
        createRequest.Headers.Add("X-Finance-Test-Auth", "true");
        using var createDenied = await client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Forbidden, createDenied.StatusCode);
        Assert.Single(sender.ReceivedCalls());

        cache.GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>()));
        using var deniedRequest = new HttpRequestMessage(HttpMethod.Get, route);
        deniedRequest.Headers.Add("X-Finance-Test-Auth", "true");
        using var denied = await client.SendAsync(deniedRequest);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await sender.Received(1).Send(Arg.Any<GetAccountingAccountsQuery>(), Arg.Any<CancellationToken>());
    }

    private sealed class AccountingOnlyControllerProvider : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
            feature.Controllers.Add(typeof(AccountingAccountsController).GetTypeInfo());
    }

    private sealed class HeaderAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "FinanceTest";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Finance-Test-Auth"] != "true")
                return Task.FromResult(AuthenticateResult.NoResult());
            var claims = new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim("admin", "true") };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }
}
