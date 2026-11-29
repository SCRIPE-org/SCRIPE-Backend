using System.Net;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Security;

/// <summary>
/// Unit tests for the free IP-geolocation fallback: success, timeout → null (USD fallback
/// upstream), private-IP skip, and disabled-fallback short-circuit. No real network calls.
/// </summary>
public class GeoLocationServiceTests
{
    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => responder(request, cancellationToken);
    }

    private static GeoLocationService Create(StubHandler handler, GeoIpOptions? options = null) =>
        new(
            new HttpClient(handler),
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<GeoLocationService>.Instance,
            Options.Create(options ?? new GeoIpOptions())
        );

    [Fact]
    public async Task Success_ReturnsUpperCaseCountry()
    {
        var svc = Create(
            new StubHandler(
                (_, _) =>
                    Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(
                                "{\"success\":true,\"country_code\":\"eg\"}"
                            ),
                        }
                    )
            )
        );

        (await svc.GetCountryFromIpAsync("203.0.113.5")).Should().Be("EG");
    }

    [Fact]
    public async Task Timeout_ReturnsNull()
    {
        var svc = Create(new StubHandler((_, _) => throw new TaskCanceledException("timeout")));
        (await svc.GetCountryFromIpAsync("203.0.113.5")).Should().BeNull();
    }

    [Fact]
    public async Task ProviderError_ReturnsNull()
    {
        var svc = Create(
            new StubHandler(
                (_, _) =>
                    Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))
            )
        );
        (await svc.GetCountryFromIpAsync("203.0.113.5")).Should().BeNull();
    }

    [Theory]
    [InlineData("192.168.1.10")]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.4")]
    [InlineData(null)]
    [InlineData("not-an-ip")]
    public async Task PrivateOrInvalidIp_SkippedReturnsNull(string? ip)
    {
        var svc = Create(
            new StubHandler(
                (_, _) =>
                    throw new InvalidOperationException(
                        "provider must not be called for non-routable/invalid IPs"
                    )
            )
        );
        (await svc.GetCountryFromIpAsync(ip)).Should().BeNull();
    }

    [Fact]
    public async Task FallbackDisabled_ReturnsNullWithoutCalling()
    {
        var svc = Create(
            new StubHandler((_, _) => throw new InvalidOperationException("must not be called")),
            new GeoIpOptions { EnableIpApiFallback = false }
        );
        (await svc.GetCountryFromIpAsync("203.0.113.5")).Should().BeNull();
    }
}
