using System.Net;
using System.Security.Claims;
using System.Text;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Services;
using CustomFields.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Services;

public sealed class FieldPolicyAvailabilityTests
{
    private const string Host = "compliance_data_inventory";

    [Fact]
    public async Task ValidEmptyPolicy_IsCachedWithoutConsultingTheFallback()
    {
        using var handler = new PolicyHandler(_ => "{}");
        using var client = Client(handler);
        var query = Substitute.For<IFieldRestrictionQuery>();
        var resolver = Resolver(client, query);

        var result = await resolver.ResolveStrictAsync(Host);
        result.IsAvailable.Should().BeTrue();
        result.RestrictedKeys.Should().BeEmpty();
        resolver.GetRestrictedKeys(Host).Should().BeEmpty();
        handler.Calls.Should().Be(1);
        query.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("transport")]
    [InlineData("timeout")]
    [InlineData("upstreamTimeout")]
    [InlineData("{\"compliance\":[null]}")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{\"compliance\":null}")]
    public async Task MissingPolicy_UsesConservativeFallbackThenRetriesSameUser(string failure)
    {
        using var handler = new PolicyHandler(call =>
            call == 1 ? failure : "{\"compliance\":[\"afterRecovery\"]}"
        );
        using var client = Client(handler);
        var query = Substitute.For<IFieldRestrictionQuery>();
        foreach (var source in new[] { Host, "compliance", "compliancedatainventory" })
        {
            query
                .GetFieldsRestrictedByAnyoneAsync(source, Arg.Any<CancellationToken>())
                .Returns(new HashSet<string> { $"cf:{source}" });
        }
        var resolver = Resolver(client, query);

        var guarded = await resolver.ResolveStrictAsync(Host);
        guarded.IsAvailable.Should().BeTrue();
        guarded
            .RestrictedKeys.SetEquals([Host, "compliance", "compliancedatainventory"])
            .Should()
            .BeTrue();

        var recovered = await resolver.ResolveStrictAsync(Host);
        recovered.IsAvailable.Should().BeTrue();
        recovered.RestrictedKeys.Should().BeEquivalentTo(new[] { "afterRecovery" });
        handler.Calls.Should().Be(2);
    }

    [Fact]
    public async Task UnavailableWithoutFallback_RefusesStrictExportAndOrdinaryReads()
    {
        using var handler = new PolicyHandler(_ => "unavailable");
        using var client = Client(handler);
        var resolver = Resolver(client);
        var result = await resolver.ResolveStrictAsync("compliance_dsr");
        result.IsAvailable.Should().BeFalse();
        Action read = () => resolver.GetRestrictedKeys(Host);
        read.Should().Throw<ServiceUnavailableException>();
    }

    [Fact]
    public async Task Cancellation_IsNeverAnEmptyPolicy()
    {
        using var handler = new PolicyHandler(_ => "transport");
        using var client = Client(handler);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var cache = new HttpUserPermissionCache(client);
        Func<Task> fetch = () => cache.GetRestrictedFieldsAsync(Guid.NewGuid(), cts.Token);
        await fetch.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(false, 503)]
    [InlineData(true, 499)]
    public async Task PolicyTransport_SeparatesTimeoutFromAbortedRequest(bool abort, int expected)
    {
        using var cts = new CancellationTokenSource();
        if (abort)
            await cts.CancelAsync();
        using var handler = new PolicyHandler(_ => "timeout");
        using var client = Client(handler);
        var context = new DefaultHttpContext { RequestAborted = cts.Token };
        var resolver = Resolver(client, http: context);
        var middleware = new GlobalExceptionMiddleware(
            _ =>
            {
                resolver.GetRestrictedKeys(Host);
                return Task.CompletedTask;
            },
            NullLogger<GlobalExceptionMiddleware>.Instance,
            Substitute.For<IHostEnvironment>()
        );

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(expected);
        handler.Calls.Should().Be(abort ? 0 : 1);
    }

    private static HttpClient Client(HttpMessageHandler handler) =>
        new(handler) { BaseAddress = new Uri("https://identity.invalid/") };

    private static CustomFieldRestrictionResolver Resolver(
        HttpClient client,
        IFieldRestrictionQuery? fallback = null,
        DefaultHttpContext? http = null
    )
    {
        var context = http ?? new DefaultHttpContext();
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                new Claim[]
                {
                    new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                    new("operational_user", "true"),
                },
                "test"
            )
        );
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var user = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            new HttpUserPermissionCache(client)
        );
        return new CustomFieldRestrictionResolver(
            user,
            NullLogger<CustomFieldRestrictionResolver>.Instance,
            fallback
        );
    }

    private sealed class PolicyHandler(Func<int, string> response) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            request.RequestUri!.AbsolutePath.Should().EndWith("/restricted-fields");
            var body = response(++Calls);
            return Task.FromResult(
                body switch
                {
                    "unavailable" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                    "transport" => throw new HttpRequestException(),
                    "timeout" => throw new TaskCanceledException(),
                    "upstreamTimeout" => throw new TimeoutException(),
                    _ => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json"),
                    },
                }
            );
        }
    }
}
