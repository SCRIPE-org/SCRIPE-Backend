using System.Net;
using System.Net.Sockets;
using Core.Infrastructure.Services;

namespace Core.Application.Tests.Services;

public sealed class SsrfSafeHttpClientHandlerFactoryTests
{
    [Fact]
    public void Create_ConfiguresRedirectsProxyAndTimeoutsSafely()
    {
        using var handler = SsrfSafeHttpClientHandlerFactory.Create();

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseProxy);
        Assert.Equal(TimeSpan.FromSeconds(5), handler.ConnectTimeout);
        Assert.Equal(TimeSpan.FromMinutes(2), handler.PooledConnectionLifetime);
        Assert.NotNull(handler.ConnectCallback);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.5.10")]
    [InlineData("192.168.1.50")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public async Task ResolveAndValidateAddressesAsync_BlocksPrivateOrReservedIpLiterals(
        string ipLiteral
    )
    {
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SsrfSafeHttpClientHandlerFactory.ResolveAndValidateAddressesAsync(ipLiteral).AsTask()
        );
    }

    [Fact]
    public async Task ResolveAndValidateAddressesAsync_BlocksSplitDnsContainingPrivateAddress()
    {
        static Task<IPAddress[]> SplitDnsResolver(string _, CancellationToken __) =>
            Task.FromResult(new[] { IPAddress.Parse("8.8.8.8"), IPAddress.Parse("10.20.30.40") });

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SsrfSafeHttpClientHandlerFactory
                .ResolveAndValidateAddressesAsync("rebind.example", dnsResolver: SplitDnsResolver)
                .AsTask()
        );
    }

    [Fact]
    public async Task ResolveAndValidateAddressesAsync_AllowsPublicDnsAndRespectsOptInPrivateFlag()
    {
        static Task<IPAddress[]> PublicDnsResolver(string _, CancellationToken __) =>
            Task.FromResult(new[] { IPAddress.Parse("8.8.8.8") });

        var publicResolved =
            await SsrfSafeHttpClientHandlerFactory.ResolveAndValidateAddressesAsync(
                "public.example",
                dnsResolver: PublicDnsResolver
            );
        Assert.Single(publicResolved);
        Assert.Equal(IPAddress.Parse("8.8.8.8"), publicResolved[0]);

        var allowedPrivate =
            await SsrfSafeHttpClientHandlerFactory.ResolveAndValidateAddressesAsync(
                "127.0.0.1",
                allowPrivateNetworks: true
            );
        Assert.Single(allowedPrivate);
    }

    [Fact]
    public async Task LiveHttpClient_BlocksLoopbackBeforeTcpConnect()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var handler = SsrfSafeHttpClientHandlerFactory.Create();
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetAsync($"http://127.0.0.1:{port}/secret")
        );
        Assert.False(listener.Pending());
    }
}
