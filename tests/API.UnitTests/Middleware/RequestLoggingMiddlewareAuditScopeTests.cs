using System.Security.Claims;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Options;
using Core.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Middleware;

/// <summary>
/// Regression tests verifying that <see cref="RequestLoggingMiddleware"/> captures
/// <see cref="ICurrentUser.EffectiveTenantId"/> on the request thread and persists the audit entry
/// inside a fresh DI scope rather than reusing the disposed request-scoped <see cref="IAuditService"/>.
/// </summary>
public sealed class RequestLoggingMiddlewareAuditScopeTests
{
    [Fact]
    public async Task InvokeAsync_UsesFreshScopeAndCapturesEffectiveTenantId()
    {
        var claimTenantId = Guid.NewGuid();
        var switchedTenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        var requestScopedAudit = Substitute.For<IAuditService>();
        var backgroundScopedAudit = Substitute.For<IAuditService>();
        var capturedLogTcs = new TaskCompletionSource<AuditLog>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        backgroundScopedAudit
            .WriteLogAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedLogTcs.TrySetResult(ci.Arg<AuditLog>());
                return Task.CompletedTask;
            });

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(actorId);
        currentUser.Username.Returns("platform-user");
        currentUser.IsOperationalUser.Returns(true);
        currentUser.EffectiveTenantId.Returns(switchedTenantId);

        var bgServices = new ServiceCollection();
        bgServices.AddSingleton(backgroundScopedAudit);
        using var bgProvider = bgServices.BuildServiceProvider();
        var scopeFactory = bgProvider.GetRequiredService<IServiceScopeFactory>();

        var reqServices = new ServiceCollection();
        reqServices.AddSingleton(currentUser);
        using var reqProvider = reqServices.BuildServiceProvider();

        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status201Created;
                return Task.CompletedTask;
            },
            logger: NullLogger<RequestLoggingMiddleware>.Instance,
            auditOptions: Options.Create(new AuditOptions { LogGetRequests = false }),
            scopeFactory: scopeFactory
        );

        var httpContext = new DefaultHttpContext { RequestServices = reqProvider };
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = "/api/v1/tenants";
        httpContext.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, actorId.ToString()),
                    new Claim("tenantId", claimTenantId.ToString()),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );

        await middleware.InvokeAsync(httpContext, requestScopedAudit);

        var completedTask = await Task.WhenAny(
            capturedLogTcs.Task,
            Task.Delay(TimeSpan.FromSeconds(5))
        );
        completedTask.Should().Be(capturedLogTcs.Task);

        var persisted = await capturedLogTcs.Task;
        persisted.TenantId.Should().Be(switchedTenantId);
        persisted.UserId.Should().Be(actorId);
        await requestScopedAudit.DidNotReceiveWithAnyArgs().WriteLogAsync(default!, default);
    }
}
