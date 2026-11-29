using System.Net;
using System.Net.Sockets;
using AstraFlow.Assertions;
using Identity.Infrastructure;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Verifies that Identity outbound HTTP clients (<c>WebhookDelivery</c>, <c>IdpConnectionProbe</c>,
/// and <see cref="DependencyInjection.CreateSsrfSafeHandler"/> used by <c>OidcClientService</c>)
/// delegate to the shared <c>Core.Infrastructure</c> <see cref="SocketsHttpHandler"/> SSRF factory
/// with redirects and proxies disabled and connect-time private/loopback blocking enforced.
/// </summary>
public sealed class IdentityHttpClientSsrfHardeningTests
{
    [Fact]
    public async Task WebhookDeliveryClient_EnforcesNoAutoRedirectAndBlocksLoopback_EvenWhenProbeAllowsPrivateNetworks()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new IdpConnectionProbeOptions(AllowPrivateNetworks: true));
        services.AddIdentityWebhooks();

        using var sp = services.BuildServiceProvider();
        var handlerFactory = sp.GetRequiredService<IHttpMessageHandlerFactory>();
        var rootHandler = ExtractPrimaryHandler<SocketsHttpHandler>(
            handlerFactory.CreateHandler("WebhookDelivery")
        );

        rootHandler.Should().NotBeNull();
        rootHandler!.AllowAutoRedirect.Should().BeFalse();
        rootHandler.UseProxy.Should().BeFalse();
        rootHandler.PooledConnectionLifetime.Should().Be(TimeSpan.FromMinutes(5));

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient("WebhookDelivery");
        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetAsync($"http://127.0.0.1:{port}/webhook")
        );

        ex.Message.Should().Contain("SSRF policy");
        listener.Pending().Should().BeFalse();
    }

    [Fact]
    public async Task IdpConnectionProbe_AndCreateSsrfSafeHandler_EnforceProductionFailClosed_AndNoAutoRedirect()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Identity:IdpTestConnection:AllowPrivateNetworks"] = "true",
                }
            )
            .Build();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var services = new ServiceCollection();
        services.AddSingleton(prodEnv);
        services.AddIdpConnectionProbe(config);

        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IdpConnectionProbeOptions>();
        options.AllowPrivateNetworks.Should().BeFalse();

        var handlerFactory = sp.GetRequiredService<IHttpMessageHandlerFactory>();
        var probePrimary = ExtractPrimaryHandler<SocketsHttpHandler>(
            handlerFactory.CreateHandler(IdpConnectionProbe.ClientName)
        );
        probePrimary.Should().NotBeNull();
        probePrimary!.AllowAutoRedirect.Should().BeFalse();
        probePrimary.UseProxy.Should().BeFalse();

        using var directHandler = Identity.Infrastructure.DependencyInjection.CreateSsrfSafeHandler(
            sp
        );
        directHandler.AllowAutoRedirect.Should().BeFalse();
        directHandler.UseProxy.Should().BeFalse();
        directHandler.ConnectTimeout.Should().Be(TimeSpan.FromSeconds(5));
        directHandler.PooledConnectionLifetime.Should().Be(TimeSpan.FromMinutes(2));

        var probeClient = sp.GetRequiredService<IHttpClientFactory>()
            .CreateClient(IdpConnectionProbe.ClientName);
        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => probeClient.GetAsync("https://127.0.0.1:9/.well-known/openid-configuration")
        );

        ex.Message.Should().Contain("SSRF policy");
    }

    [Fact]
    public void IdpConnectionProbe_PreservesAllowPrivateNetworksInDevelopment_WhileDisablingAutoRedirect()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Identity:IdpTestConnection:AllowPrivateNetworks"] = "true",
                }
            )
            .Build();

        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var services = new ServiceCollection();
        services.AddSingleton(devEnv);
        services.AddIdpConnectionProbe(config);

        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IdpConnectionProbeOptions>().AllowPrivateNetworks.Should().BeTrue();

        using var devHandler = Identity.Infrastructure.DependencyInjection.CreateSsrfSafeHandler(
            sp
        );
        devHandler.AllowAutoRedirect.Should().BeFalse();
        devHandler.UseProxy.Should().BeFalse();
    }

    private static T? ExtractPrimaryHandler<T>(HttpMessageHandler handler)
        where T : HttpMessageHandler
    {
        var current = handler;
        while (current is DelegatingHandler delegating && delegating.InnerHandler is not null)
        {
            current = delegating.InnerHandler;
        }

        return current as T;
    }
}
