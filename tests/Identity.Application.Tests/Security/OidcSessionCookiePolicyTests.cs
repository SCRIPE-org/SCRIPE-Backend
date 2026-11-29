using System.Security.Claims;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Verifies that the Identity <c>OidcSession</c> authentication cookie applies matching
/// <c>SameSite</c> and <c>Secure</c> attributes across sign-in (<c>Append</c>) and sign-out
/// (<c>Delete</c>) for Production, Development <c>http://localhost:3000</c>, and Development
/// <c>*.localhost</c> subdomain origins.
/// </summary>
public sealed class OidcSessionCookiePolicyTests
{
    /// <summary>
    /// Ensures <see cref="Identity.Infrastructure.DependencyInjection.ConfigureOidcSessionCookie"/>
    /// aligns <c>SignInAsync</c> and <c>SignOutAsync</c> cookie security attributes across
    /// environments and origin/referer headers.
    /// </summary>
    /// <param name="environmentName">Host environment name.</param>
    /// <param name="originHeader">Optional incoming <c>Origin</c> header.</param>
    /// <param name="refererHeader">Optional incoming <c>Referer</c> header.</param>
    /// <param name="expectCrossSiteSecure">
    /// Whether <c>SameSite=None; Secure</c> is expected instead of <c>SameSite=Lax</c> without <c>Secure</c>.
    /// </param>
    /// <returns>A task representing the asynchronous OIDC session cookie verification.</returns>
    [Theory]
    [InlineData("Production", null, null, true)]
    [InlineData("Production", "http://localhost:3000", null, true)]
    [InlineData("Development", null, null, false)]
    [InlineData("Development", "http://localhost:3000", null, false)]
    [InlineData("Development", "http://scripe.localhost:3000", null, true)]
    [InlineData("Development", null, "http://scripe.localhost:3000/connect/authorize", true)]
    public async Task OidcSessionCookie_SignInAndSignOut_MatchAttributesAcrossEnvironmentsAndOrigins(
        string environmentName,
        string? originHeader,
        string? refererHeader,
        bool expectCrossSiteSecure
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Branding:CookiePrefix"] = "scr" }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services
            .AddAuthentication()
            .AddCookie(
                "OidcSession",
                options =>
                    Identity.Infrastructure.DependencyInjection.ConfigureOidcSessionCookie(
                        options,
                        config,
                        env
                    )
            );

        await using var sp = services.BuildServiceProvider();

        string setCookie;
        await using (var signInScope = sp.CreateAsyncScope())
        {
            var authService =
                signInScope.ServiceProvider.GetRequiredService<IAuthenticationService>();
            var signInContext = CreateHttpContext(
                signInScope.ServiceProvider,
                originHeader,
                refererHeader
            );
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "admin-1")], "OidcSession")
            );
            await authService.SignInAsync(signInContext, "OidcSession", principal, null);
            setCookie = signInContext.Response.Headers.SetCookie.ToString();
        }

        string deleteCookie;
        await using (var signOutScope = sp.CreateAsyncScope())
        {
            var authService =
                signOutScope.ServiceProvider.GetRequiredService<IAuthenticationService>();
            var signOutContext = CreateHttpContext(
                signOutScope.ServiceProvider,
                originHeader,
                refererHeader
            );
            await authService.SignOutAsync(signOutContext, "OidcSession", null);
            deleteCookie = signOutContext.Response.Headers.SetCookie.ToString();
        }

        setCookie.Should().Contain("scr.oidc.session=");
        setCookie.Should().Contain("httponly");
        deleteCookie.Should().Contain("scr.oidc.session=;");
        deleteCookie.Should().Contain("expires=Thu, 01 Jan 1970");

        if (expectCrossSiteSecure)
        {
            setCookie.Should().Contain("samesite=none");
            setCookie.Should().Contain("; secure");
            deleteCookie.Should().Contain("samesite=none");
            deleteCookie.Should().Contain("; secure");
        }
        else
        {
            setCookie.Should().Contain("samesite=lax");
            setCookie.Should().NotContain("; secure");
            deleteCookie.Should().Contain("samesite=lax");
            deleteCookie.Should().NotContain("; secure");
        }
    }

    private static DefaultHttpContext CreateHttpContext(
        IServiceProvider serviceProvider,
        string? originHeader,
        string? refererHeader
    )
    {
        var context = new DefaultHttpContext { RequestServices = serviceProvider };

        if (originHeader is not null)
        {
            context.Request.Headers.Origin = originHeader;
        }

        if (refererHeader is not null)
        {
            context.Request.Headers.Referer = refererHeader;
        }

        return context;
    }
}
