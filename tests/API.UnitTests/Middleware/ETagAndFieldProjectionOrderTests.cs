using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Middleware;

/// <summary>
/// Regression tests verifying that <see cref="ETagMiddleware"/> wraps
/// <see cref="FieldProjectionMiddleware"/> so ETags match the projected response body (never
/// leaking hashes of restricted fields), always restores <see cref="HttpResponse.Body"/>, and
/// bypasses buffering for downloads or bodies exceeding 5 MB.
/// </summary>
public sealed class ETagAndFieldProjectionOrderTests
{
    [Fact]
    public void MiddlewarePipeline_RegistersETagMiddlewareBeforeFieldProjectionMiddleware()
    {
        var repoRoot = FindRepoRoot();
        var pipelinePath = Path.Combine(
            repoRoot,
            "src",
            "Host",
            "API",
            "Extensions",
            "MiddlewarePipeline.cs"
        );
        var source = File.ReadAllText(pipelinePath);

        var logIndex = source.IndexOf("app.UseRequestLogging();", StringComparison.Ordinal);
        var etagIndex = source.IndexOf(
            "app.UseMiddleware<ETagMiddleware>();",
            StringComparison.Ordinal
        );
        var flsIndex = source.IndexOf(
            "app.UseMiddleware<FieldProjectionMiddleware>();",
            StringComparison.Ordinal
        );

        logIndex.Should().BeGreaterThan(0);
        etagIndex.Should().BeGreaterThan(0);
        flsIndex.Should().BeGreaterThan(0);
        logIndex.Should().BeLessThan(etagIndex);
        etagIndex.Should().BeLessThan(flsIndex);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_SkipsRewrite_WhenResponseHasAlreadyStarted()
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var generalMw = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("mid-stream failure"),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            env
        );
        var startedContext = new DefaultHttpContext();
        startedContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());
        var body = new MemoryStream();
        startedContext.Response.Body = body;

        var generalAct = async () => await generalMw.InvokeAsync(startedContext);
        await generalAct.Should().NotThrowAsync();
        body.Length.Should().Be(0);

        var cancelMw = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException("disconnect"),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            env
        );
        var cancelContext = new DefaultHttpContext();
        cancelContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());
        var cancelAct = async () => await cancelMw.InvokeAsync(cancelContext);
        await cancelAct.Should().NotThrowAsync();
    }

    private sealed class StartedResponseFeature : IHttpResponseFeature
    {
        public int StatusCode
        {
            get => StatusCodes.Status200OK;
            set => throw new InvalidOperationException("StatusCode cannot be set after start.");
        }

        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted => true;

        public void OnStarting(Func<object, Task> callback, object state) { }

        public void OnCompleted(Func<object, Task> callback, object state) { }
    }

    [Fact]
    public async Task ETagOverFieldProjection_HashesProjectedBody_NotRestrictedFields()
    {
        var (status1, body1, etag1) = await ExecutePipelineAsync(
            """{"id":"1","name":"Alice","email":"secret-one@example.com"}"""
        );
        var (status2, body2, etag2) = await ExecutePipelineAsync(
            """{"id":"1","name":"Alice","email":"secret-two@example.com"}"""
        );

        status1.Should().Be(StatusCodes.Status200OK);
        status2.Should().Be(StatusCodes.Status200OK);

        using var doc = JsonDocument.Parse(body1);
        doc.RootElement.GetProperty("email").ValueKind.Should().Be(JsonValueKind.Null);

        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(body1));
        var expectedETag = $"\"{Convert.ToHexString(expectedHash)[..16]}\"";

        etag1.Should().Be(expectedETag);
        etag2.Should().Be(expectedETag);
        body1.Should().Be(body2);

        // Conditional GET with matching projected ETag must return 304 with empty body
        var (notModifiedStatus, notModifiedBody, _) = await ExecutePipelineAsync(
            """{"id":"1","name":"Alice","email":"secret-one@example.com"}""",
            ifNoneMatch: expectedETag
        );
        notModifiedStatus.Should().Be(StatusCodes.Status304NotModified);
        notModifiedBody.Should().BeEmpty();
    }

    [Fact]
    public async Task ETagMiddleware_RestoresOriginalResponseBody_WhenDownstreamThrows()
    {
        var middleware = new ETagMiddleware(
            _ => throw new InvalidOperationException("boom"),
            NullLogger<ETagMiddleware>.Instance
        );
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        var originalBody = new MemoryStream();
        context.Response.Body = originalBody;

        var act = async () => await middleware.InvokeAsync(context);
        await act.Should().ThrowAsync<InvalidOperationException>();

        Assert.Same(originalBody, context.Response.Body);
    }

    [Fact]
    public async Task ETagMiddleware_SkipsBufferingAndETag_ForContentDispositionDownloads()
    {
        var payload = Encoding.UTF8.GetBytes("file-download-bytes");
        var middleware = new ETagMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.Headers.ContentDisposition = "attachment; filename=\"report.csv\"";
                await ctx.Response.Body.WriteAsync(payload);
            },
            NullLogger<ETagMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        var originalBody = new MemoryStream();
        context.Response.Body = originalBody;

        await middleware.InvokeAsync(context);

        context.Response.Headers.ContainsKey("ETag").Should().BeFalse();
        Assert.Same(originalBody, context.Response.Body);
        originalBody.ToArray().Should().Equal(payload);
    }

    [Fact]
    public async Task ETagMiddleware_SkipsBufferingAndETag_WhenBodyExceedsFiveMegabytes()
    {
        var chunk = new byte[1024 * 1024]; // 1 MB
        var middleware = new ETagMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                for (var i = 0; i < 6; i++)
                {
                    await ctx.Response.Body.WriteAsync(chunk);
                }
            },
            NullLogger<ETagMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        var originalBody = new MemoryStream();
        context.Response.Body = originalBody;

        await middleware.InvokeAsync(context);

        context.Response.Headers.ContainsKey("ETag").Should().BeFalse();
        Assert.Same(originalBody, context.Response.Body);
        originalBody.Length.Should().Be(6L * 1024 * 1024);
    }

    private static async Task<(int StatusCode, string Body, string? ETag)> ExecutePipelineAsync(
        string unprojectedJson,
        string? ifNoneMatch = null
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var fls = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(unprojectedJson, Encoding.UTF8);
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            env
        );

        var etag = new ETagMiddleware(
            ctx => fls.InvokeAsync(ctx, currentUser),
            NullLogger<ETagMiddleware>.Instance
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        if (ifNoneMatch is not null)
        {
            context.Request.Headers.IfNoneMatch = ifNoneMatch;
        }

        context.Items["RestrictedFields"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "email",
        };
        var originalBody = new MemoryStream();
        context.Response.Body = originalBody;

        await etag.InvokeAsync(context);

        Assert.Same(originalBody, context.Response.Body);
        return (
            context.Response.StatusCode,
            Encoding.UTF8.GetString(originalBody.ToArray()),
            context.Response.Headers.ETag.FirstOrDefault()
        );
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate SCRIPE-Backend.slnx.");
    }
}
