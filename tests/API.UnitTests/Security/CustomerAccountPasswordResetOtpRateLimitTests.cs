using System.Net;
using System.Reflection;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.UnitTests.Security;

public sealed class CustomerAccountPasswordResetOtpRateLimitTests
{
    [Fact]
    public void CustomerAccountResetPassword_UsesPasswordResetRateLimit()
    {
        var method = typeof(CustomerAccountAuthController).GetMethod(
            nameof(CustomerAccountAuthController.ResetPassword)
        );

        var limit = method?.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(limit);
        Assert.Equal("password-reset", limit.PolicyName);
    }

    [Fact]
    public async Task PasswordResetPolicy_ShouldPartitionByNormalizedPathAndIp_WhileEnforcingLimit()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:PasswordResetLimit"] = "2",
                    ["RateLimiting:PasswordResetWindowMinutes"] = "15",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRateLimitingConfiguration(config);
        await using var sp = services.BuildServiceProvider();

        var app = new ApplicationBuilder(sp);
        app.UseRateLimitingConfiguration(config);
        app.Run(ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });
        var pipeline = app.Build();

        async Task<int> SendAsync(string path)
        {
            var ctx = new DefaultHttpContext { RequestServices = sp };
            ctx.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
            ctx.Request.Method = HttpMethods.Post;
            ctx.Request.Path = path;
            ctx.Response.Body = new MemoryStream();
            ctx.SetEndpoint(
                new Endpoint(
                    _ => Task.CompletedTask,
                    new EndpointMetadataCollection(
                        new EnableRateLimitingAttribute("password-reset")
                    ),
                    "password-reset-test"
                )
            );
            await pipeline(ctx);
            return ctx.Response.StatusCode;
        }

        (await SendAsync("/api/v1/auth/customer-account/request-password-reset")).Should().Be(200);
        (await SendAsync("/api/v1/auth/customer-account/request-password-reset")).Should().Be(200);
        (await SendAsync("/API/V1/auth/customer-account/request-password-reset/")).Should().Be(429);

        (await SendAsync("/api/v1/auth/customer-account/verify-reset-otp")).Should().Be(200);
        (await SendAsync("/api/v1/auth/customer-account/verify-reset-otp")).Should().Be(200);
        (await SendAsync("/api/v1/auth/customer-account/verify-reset-otp")).Should().Be(429);

        (await SendAsync("/api/v1/auth/customer-account/reset-password")).Should().Be(200);
    }
}
