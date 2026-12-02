using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit and Kestrel framing tests for Slice I1 HTTP host hardening (<see cref="HostConfiguration"/>,
/// <see cref="SecurityConfiguration"/>, <see cref="PlatformHealthController"/>, and <see cref="MiddlewarePipeline"/>).
/// </summary>
public sealed class HostFramingAndSecurityHeadersTests
{
    [Fact]
    public void ConfigureKestrelOptions_SuppressesServerBannerAndEnforcesBoundedLimits()
    {
        var options = new KestrelServerOptions();

        HostConfiguration.ConfigureKestrelOptions(options);

        options.AddServerHeader.Should().BeFalse();
        options.Limits.MaxRequestBodySize.Should().Be(55L * 1024 * 1024);
        options.Limits.MaxConcurrentConnections.Should().Be(1000);
        options.Limits.RequestHeadersTimeout.Should().Be(TimeSpan.FromSeconds(30));
        options.Limits.MaxRequestHeaderCount.Should().Be(100);
        options.Limits.MaxRequestHeadersTotalSize.Should().Be(32 * 1024);
        options.Limits.MaxRequestLineSize.Should().Be(8 * 1024);
        options.Limits.KeepAliveTimeout.Should().Be(TimeSpan.FromSeconds(120));
    }

    [Fact]
    public void AddSecurityConfiguration_ConfiguresOneYearHstsWithSubdomains()
    {
        var services = new ServiceCollection();
        services.AddSecurityConfiguration();
        using var sp = services.BuildServiceProvider();

        var hsts = sp.GetRequiredService<IOptions<HstsOptions>>().Value;

        hsts.MaxAge.Should().Be(TimeSpan.FromDays(365));
        hsts.IncludeSubDomains.Should().BeTrue();
        hsts.Preload.Should().BeFalse();
    }

    [Fact]
    public void ApplyDefaultSecurityHeaders_SetsIndexerHeadersWithoutDuplicates()
    {
        var headers = new HeaderDictionary
        {
            ["X-Frame-Options"] = "SAMEORIGIN",
            ["X-XSS-Protection"] = "1; mode=block",
        };

        var origins = new[] { "https://admin.scripe.org", "https://auth.scripe.org" };
        SecurityConfiguration.ApplyDefaultSecurityHeaders(headers, origins);
        SecurityConfiguration.ApplyDefaultSecurityHeaders(headers, origins);

        headers["X-Content-Type-Options"].ToArray().Should().Equal("nosniff");
        headers["X-Frame-Options"].ToArray().Should().Equal("DENY");
        headers["X-XSS-Protection"].ToArray().Should().Equal("0");
        headers["Referrer-Policy"].ToArray().Should().Equal("strict-origin-when-cross-origin");
        headers["Cross-Origin-Opener-Policy"].ToArray().Should().Equal("same-origin");
        headers["Permissions-Policy"].ToArray().Should().HaveCount(1);
        headers["Content-Security-Policy"]
            .ToString()
            .Should()
            .Contain("script-src 'self'")
            .And.Contain("frame-ancestors 'none'")
            .And.Contain("form-action 'self' https://admin.scripe.org https://auth.scripe.org");
    }

    [Fact]
    public void SamlPostBindingCsp_AppliesOnlyToSamlSsoHtmlResponses()
    {
        var samlHtmlCtx = new DefaultHttpContext();
        samlHtmlCtx.Request.Path = "/api/v1/auth/saml/sso";
        samlHtmlCtx.Response.StatusCode = StatusCodes.Status200OK;
        samlHtmlCtx.Response.ContentType = "text/html; charset=utf-8";

        SecurityConfiguration.IsSamlPostBindingHtmlResponse(samlHtmlCtx).Should().BeTrue();
        SecurityConfiguration
            .BuildSamlPostBindingCsp(isDevelopment: false)
            .Should()
            .Contain("script-src 'unsafe-inline'")
            .And.Contain("form-action https:")
            .And.NotContain("http:");
        SecurityConfiguration
            .BuildSamlPostBindingCsp(isDevelopment: true)
            .Should()
            .Contain("form-action https: http:");

        var jsonErrorCtx = new DefaultHttpContext();
        jsonErrorCtx.Request.Path = "/api/v1/auth/saml/sso";
        jsonErrorCtx.Response.StatusCode = StatusCodes.Status400BadRequest;
        jsonErrorCtx.Response.ContentType = "application/json";
        SecurityConfiguration.IsSamlPostBindingHtmlResponse(jsonErrorCtx).Should().BeFalse();

        var loginCtx = new DefaultHttpContext();
        loginCtx.Request.Path = "/api/v1/auth/admin/login";
        loginCtx.Response.StatusCode = StatusCodes.Status200OK;
        loginCtx.Response.ContentType = "text/html";
        SecurityConfiguration.IsSamlPostBindingHtmlResponse(loginCtx).Should().BeFalse();
    }

    [Fact]
    public void PlatformHealthController_DisablesResponseCaching()
    {
        var method = typeof(PlatformHealthController).GetMethod(
            nameof(PlatformHealthController.GetHealth)
        );
        method.Should().NotBeNull();

        var attr = method!.GetCustomAttribute<ResponseCacheAttribute>();
        attr.Should().NotBeNull();
        attr!.NoStore.Should().BeTrue();
        attr.Location.Should().Be(ResponseCacheLocation.None);
    }

    [Fact]
    public async Task KestrelHost_RejectsConflictingClAndTeFraming_AndOmitsServerBanner()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Security:EnableSecurityHeaders"] = "true",
                ["Security:EnableHsts"] = "false",
                ["Cors:AllowedOrigins:0"] = "https://admin.scripe.org",
            }
        );
        builder.WebHost.ConfigureKestrel(options =>
        {
            HostConfiguration.ConfigureKestrelOptions(options);
            options.Listen(IPAddress.Loopback, 0);
        });

        await using var app = builder.Build();
        app.UseSecurityConfiguration(builder.Configuration);
        app.MapGet("/ok", () => Results.Ok(new { status = "ok" }));
        app.MapPost(
            "/echo",
            async (HttpRequest req) =>
            {
                using var sr = new StreamReader(req.Body, Encoding.UTF8);
                var body = await sr.ReadToEndAsync();
                return Results.Ok(
                    new { body, hasContentLength = req.Headers.ContainsKey("Content-Length") }
                );
            }
        );
        app.MapGet(
            "/api/v1/auth/saml/sso",
            () => Results.Content("<html><body><form></form></body></html>", "text/html")
        );

        await app.StartAsync();
        try
        {
            var address = app.Urls.Single();
            var port = new Uri(address).Port;

            // 1. Conflicting Content-Length + Transfer-Encoding without Connection: close:
            //    RFC 9112 §6.3 — Kestrel overrides CL with TE:chunked, strips Content-Length,
            //    and forces Connection: close to prevent HTTP/1.1 keep-alive smuggling desync.
            using (var tcp = new TcpClient())
            {
                await tcp.ConnectAsync(IPAddress.Loopback, port);
                await using var stream = tcp.GetStream();
                var rawRequest =
                    "POST /echo HTTP/1.1\r\n"
                    + $"Host: 127.0.0.1:{port}\r\n"
                    + "Content-Length: 6\r\n"
                    + "Transfer-Encoding: chunked\r\n\r\n"
                    + "5\r\nhello\r\n0\r\n\r\n";
                var bytes = Encoding.ASCII.GetBytes(rawRequest);
                await stream.WriteAsync(bytes);
                await stream.FlushAsync();

                using var reader = new StreamReader(stream, Encoding.ASCII);
                var rawResponse = await reader.ReadToEndAsync();
                rawResponse.Should().StartWith("HTTP/1.1 200");
                rawResponse.Should().Contain("\"body\":\"hello\"");
                rawResponse.Should().Contain("\"hasContentLength\":false");
                rawResponse.ToLowerInvariant().Should().Contain("\r\nconnection: close");
                rawResponse.ToLowerInvariant().Should().NotContain("\r\nserver:");
            }

            // 2. Duplicate differing Content-Length headers MUST be rejected 400 by Kestrel
            using (var tcpDup = new TcpClient())
            {
                await tcpDup.ConnectAsync(IPAddress.Loopback, port);
                await using var stream = tcpDup.GetStream();
                var rawDup =
                    "POST /echo HTTP/1.1\r\n"
                    + $"Host: 127.0.0.1:{port}\r\n"
                    + "Content-Length: 5\r\n"
                    + "Content-Length: 6\r\n"
                    + "Connection: close\r\n\r\n"
                    + "hello";
                var bytes = Encoding.ASCII.GetBytes(rawDup);
                await stream.WriteAsync(bytes);
                await stream.FlushAsync();

                using var reader = new StreamReader(stream, Encoding.ASCII);
                var rawResponse = await reader.ReadToEndAsync();
                rawResponse.Should().StartWith("HTTP/1.1 400");
                rawResponse.ToLowerInvariant().Should().NotContain("\r\nserver:");
            }

            // 2. Normal request receives hardened security headers without Server banner
            using var http = new HttpClient { BaseAddress = new Uri(address) };
            var okResp = await http.GetAsync("/ok");
            okResp.StatusCode.Should().Be(HttpStatusCode.OK);
            okResp.Headers.Contains("Server").Should().BeFalse();
            okResp.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
            okResp.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
            okResp.Headers.GetValues("X-XSS-Protection").Should().Equal("0");
            okResp.Headers.GetValues("Cross-Origin-Opener-Policy").Should().Equal("same-origin");

            // 3. SAML POST binding HTML response overrides CSP for external SP ACS form submission
            var samlResp = await http.GetAsync("/api/v1/auth/saml/sso");
            samlResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var samlCsp = string.Join("", samlResp.Headers.GetValues("Content-Security-Policy"));
            samlCsp
                .Should()
                .Contain("form-action https:")
                .And.Contain("script-src 'unsafe-inline'");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public void MiddlewarePipeline_MapsMetricsWithPlatformAdminPolicy_AndRunsHangfirePostAuth()
    {
        var repoRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var pipelinePath = Path.Combine(
            repoRoot,
            "src",
            "Host",
            "API",
            "Extensions",
            "MiddlewarePipeline.cs"
        );
        var source = File.ReadAllText(pipelinePath);

        source.Should().Contain("MapPrometheusScrapingEndpoint(\"/metrics\")");
        source.Should().Contain(".RequireAuthorization(\"PlatformAdminPolicy\")");

        var authIdx = source.IndexOf("app.UseAuthorization();", StringComparison.Ordinal);
        var bgIdx = source.IndexOf(
            "app.UseBackgroundJobsConfiguration(configuration);",
            StringComparison.Ordinal
        );
        authIdx.Should().BeGreaterThan(0);
        bgIdx.Should().BeGreaterThan(authIdx);
    }
}
