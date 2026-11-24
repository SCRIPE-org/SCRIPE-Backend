using API.Security;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Options;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies <see cref="DynamicVerifiedCorsPolicyProvider"/> preserves the base CORS policy's
/// <see cref="CorsPolicy.SupportsCredentials"/> flag rather than elevating non-credentialed policies.
/// </summary>
public sealed class DynamicVerifiedCorsCredentialsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetPolicyAsync_VerifiedCustomOrigin_PreservesBaseSupportsCredentialsFlag(
        bool baseAllowsCredentials
    )
    {
        var corsOptions = new CorsOptions();
        corsOptions.AddPolicy(
            "TestPolicy",
            builder =>
            {
                builder.WithOrigins("https://admin.scripe.org").AllowAnyHeader().AllowAnyMethod();
                if (baseAllowsCredentials)
                    builder.AllowCredentials();
            }
        );

        var evaluator = Substitute.For<IVerifiedOriginEvaluator>();
        evaluator
            .IsVerifiedOriginAsync("https://portal.club.org", Arg.Any<CancellationToken>())
            .Returns(true);

        var services = new ServiceCollection();
        services.AddSingleton(
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    EnableDynamicVerifiedDomainCorsAndCsrf = true,
                }
            )
        );
        services.AddSingleton(evaluator);

        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };
        context.Request.Headers.Origin = "https://portal.club.org";

        var provider = new DynamicVerifiedCorsPolicyProvider(MsOptions.Create(corsOptions));
        var resolved = await provider.GetPolicyAsync(context, "TestPolicy");

        resolved.Should().NotBeNull();
        resolved!.IsOriginAllowed("https://portal.club.org").Should().BeTrue();
        resolved.SupportsCredentials.Should().Be(baseAllowsCredentials);
    }
}
