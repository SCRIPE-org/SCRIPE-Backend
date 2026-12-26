using System.Security.Claims;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace API.UnitTests.Extensions;

public sealed class OptionalIntegrationsCompositionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task WithoutIntegrations_OnlyOrdinaryRequestsReachNextPolicy(
        bool hasKey,
        bool signedIn
    )
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var identity = signedIn ? new ClaimsIdentity("Cookies") : new ClaimsIdentity();
        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new ClaimsPrincipal(identity),
        };
        using var response = new MemoryStream();
        context.Response.Body = response;
        if (hasKey)
        {
            context.Request.Headers["X-API-Key"] = "synthetic-unavailable";
        }

        // Exercise conventional middleware binding without a listener or database.
        var calls = 0;
        var pipeline = BuildPipeline(
            provider,
            _ =>
            {
                calls++;
                return Task.CompletedTask;
            }
        );
        await pipeline(context);

        calls.Should().Be(hasKey ? 0 : 1);
        ReferenceEquals(context.User.Identity, identity).Should().BeTrue();
        if (hasKey)
        {
            context.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
            response.Position = 0;
            using var reader = new StreamReader(response);
            var body = await reader.ReadToEndAsync();
            body.Contains("synthetic-unavailable", StringComparison.Ordinal).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("first", "second")]
    [InlineData("", "second")]
    public async Task MalformedKey_DoesNotFallBackToExistingPrincipal(params string[] values)
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = provider,
            User = new ClaimsPrincipal(new ClaimsIdentity("Cookies")),
        };
        context.Request.Headers["X-API-Key"] = new StringValues(values);

        var pipeline = BuildPipeline(
            provider,
            _ => throw new InvalidOperationException("Unexpected fallback.")
        );
        await pipeline(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task OrdinaryRequest_DoesNotInstantiateRegisteredKeyServices()
    {
        var services = new ServiceCollection();
        services.AddScoped<IntegrationsDbContext>(_ =>
            throw new InvalidOperationException("Unexpected key store resolution.")
        );
        services.AddScoped<ICacheService>(_ =>
            throw new InvalidOperationException("Unexpected cache resolution.")
        );
        services.AddScoped<IAdminPermissionCache>(_ =>
            throw new InvalidOperationException("Unexpected permission cache resolution.")
        );
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var pipeline = BuildPipeline(
            provider,
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status204NoContent;
                return Task.CompletedTask;
            }
        );

        await pipeline(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeyRequest_MissingCacheOrPermissionService_StopsBeforeLookup(bool hasCache)
    {
        var services = new ServiceCollection();
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions(),
            Substitute.For<ICurrentUser>()
        ));
        if (hasCache)
        {
            services.AddSingleton(Substitute.For<ICacheService>());
        }
        else
        {
            services.AddSingleton(Substitute.For<IAdminPermissionCache>());
        }

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers["X-API-Key"] = "synthetic-unavailable";
        var pipeline = BuildPipeline(
            provider,
            _ => throw new InvalidOperationException("Unexpected fallback.")
        );

        await pipeline(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
    }

    private static RequestDelegate BuildPipeline(IServiceProvider services, RequestDelegate next)
    {
        var builder = new ApplicationBuilder(services);
        builder.UseMiddleware<ApiKeyUsageMiddleware>();
        builder.Run(next);
        return builder.Build();
    }
}
