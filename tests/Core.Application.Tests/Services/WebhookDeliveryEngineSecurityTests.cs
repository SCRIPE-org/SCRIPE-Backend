using System.Net;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Domain.Entities;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Core.Application.Tests.Services;

public sealed class WebhookDeliveryEngineSecurityTests
{
    [Theory]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:10.20.30.40")]
    [InlineData("100.64.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("::8.8.8.8")]
    [InlineData("64:ff9b::a9fe:a9fe")]
    [InlineData("64:ff9b::c0a8:0101")]
    [InlineData("64:ff9b:1::808:808")]
    [InlineData("2001::1")]
    [InlineData("2001:2::1")]
    [InlineData("2001:10::1")]
    [InlineData("2002:808:808::1")]
    [InlineData("100::1")]
    [InlineData("100:0:0:1::1")]
    [InlineData("3fff::1")]
    [InlineData("5f00::1")]
    public void IsPrivateOrReservedIp_RejectsNonPublicAndMappedAddresses(string address)
    {
        var ip = IPAddress.Parse(address);

        Assert.True(WebhookDeliveryEngine.IsPrivateOrReservedIp(ip));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("2001:4860:4860::8888")]
    [InlineData("64:ff9b::808:808")]
    public void IsPrivateOrReservedIp_AllowsPublicUnicastAddresses(string address)
    {
        var ip = IPAddress.Parse(address);

        Assert.False(WebhookDeliveryEngine.IsPrivateOrReservedIp(ip));
    }

    [Fact]
    public async Task DeliverAsync_OnlyReadsBoundedResponsePreview()
    {
        const int responseBodyLength = 100_000;
        var responseStream = new TrackingStream(
            Encoding.UTF8.GetBytes(new string('x', responseBodyLength))
        );
        using var client = new HttpClient(new StaticResponseHandler(responseStream));
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient("WebhookDelivery").Returns(client);
        var engine = new WebhookDeliveryEngine(
            httpClientFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings())
        );
        var subscription = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            Url = "https://8.8.8.8/webhook",
            Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
        };

        var result = await engine.DeliverAsync(
            subscription,
            "webhook.test",
            "{}",
            Guid.NewGuid(),
            attemptNumber: 1,
            eventTenantId: null
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(2_048, result.ResponseBody?.Length);
        Assert.True(responseStream.BytesRead < responseBodyLength);
    }

    private sealed class StaticResponseHandler(Stream responseStream) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(responseStream),
                }
            );
    }

    private sealed class TrackingStream(byte[] content) : MemoryStream(content, writable: false)
    {
        public long BytesRead { get; private set; }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            BytesRead += read;
            return read;
        }

        public override async Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        )
        {
            var read = await base.ReadAsync(buffer, offset, count, cancellationToken);
            BytesRead += read;
            return read;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            var read = base.Read(buffer);
            BytesRead += read;
            return read;
        }
    }
}
