using System.Text;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Identity.Application.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Regression tests verifying <see cref="CookieAuthMiddleware"/> emits <c>Set-Cookie</c>
/// eviction headers BEFORE copying buffered response bytes to the live output stream (so
/// Kestrel <c>Response.HasStarted == true</c> never suppresses cookie deletion on <c>401</c>,
/// <c>403 CROSS_PORTAL_PRINCIPAL_MISMATCH</c>, or <c>200</c> logout responses).
/// </summary>
public sealed class CookieRefreshEvictionSecurityTests
{
    private sealed class HasStartedTrackingResponseFeature : IHttpResponseFeature
    {
        private readonly HttpResponseFeature _inner = new();

        public bool Started { get; private set; }

        public int StatusCode
        {
            get => _inner.StatusCode;
            set => _inner.StatusCode = value;
        }

        public string? ReasonPhrase
        {
            get => _inner.ReasonPhrase;
            set => _inner.ReasonPhrase = value;
        }

        public IHeaderDictionary Headers
        {
            get => _inner.Headers;
            set => _inner.Headers = value;
        }

        public Stream Body
        {
            get => _inner.Body;
            set => _inner.Body = value;
        }

        public bool HasStarted => Started;

        public void MarkStarted() => Started = true;

        public void OnStarting(Func<object, Task> callback, object state) =>
            _inner.OnStarting(callback, state);

        public void OnCompleted(Func<object, Task> callback, object state) =>
            _inner.OnCompleted(callback, state);
    }

    private sealed class StartOnWriteStream(Action onFirstWrite) : Stream
    {
        private readonly MemoryStream _inner = new();
        private bool _started;

        private void SignalStart()
        {
            if (!_started)
            {
                _started = true;
                onFirstWrite();
            }
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => true;
        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) =>
            _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);

        public override void SetLength(long value) => _inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count)
        {
            SignalStart();
            _inner.Write(buffer, offset, count);
        }

        public override async Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        )
        {
            SignalStart();
            await _inner.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            SignalStart();
            return _inner.WriteAsync(buffer, cancellationToken);
        }

        public string GetText() => Encoding.UTF8.GetString(_inner.ToArray());
    }

    [Theory]
    [InlineData(
        "/api/v1/auth/user/refresh",
        StatusCodes.Status401Unauthorized,
        "{\"errorCode\":\"INVALID_REFRESH_TOKEN\"}"
    )]
    [InlineData(
        "/api/v1/auth/user/refresh",
        StatusCodes.Status403Forbidden,
        "{\"errorCode\":\"CROSS_PORTAL_PRINCIPAL_MISMATCH\"}"
    )]
    [InlineData("/api/v1/auth/user/logout", StatusCodes.Status200OK, "{\"ok\":true}")]
    public async Task CookieAuthMiddleware_EmitsEvictionCookiesBeforeResponseStartsOnLiveStream(
        string path,
        int statusCode,
        string responseJson
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = statusCode;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(responseJson);
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            federationOptions: MsOptions.Create(new CentralFederationOptions { Enabled = true })
        );

        var responseFeature = new HasStartedTrackingResponseFeature();
        var bodyStream = new StartOnWriteStream(responseFeature.MarkStarted);
        responseFeature.Body = bodyStream;

        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature());
        features.Set<IHttpResponseFeature>(responseFeature);
        features.Set<IHttpResponseBodyFeature>(new StreamResponseBodyFeature(bodyStream));

        var context = new DefaultHttpContext(features);
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = path;
        context.Request.Headers.Cookie = "scr_refresh_token=stale-direct-rt";

        await middleware.InvokeAsync(context);

        responseFeature.Started.Should().BeTrue();
        bodyStream.GetText().Should().Be(responseJson);
        var setCookie = responseFeature.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scr_refresh_token=;");
    }
}
