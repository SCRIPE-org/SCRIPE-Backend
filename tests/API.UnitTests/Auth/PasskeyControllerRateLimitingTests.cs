using System.Collections;
using System.Reflection;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace API.UnitTests.Auth;

/// <summary>
/// Regression tests verifying PK-05 rate-limiting policies on <see cref="PasskeyController"/>
/// endpoints match policies registered by <see cref="RateLimitingConfiguration"/>.
/// </summary>
public sealed class PasskeyControllerRateLimitingTests
{
    [Theory]
    [InlineData(nameof(PasskeyController.BeginRegistration), "mutation-api")]
    [InlineData(nameof(PasskeyController.CompleteRegistration), "mutation-api")]
    [InlineData(nameof(PasskeyController.ListPasskeys), "read-api")]
    [InlineData(nameof(PasskeyController.RemovePasskey), "mutation-api")]
    [InlineData(nameof(PasskeyController.RenamePasskey), "mutation-api")]
    [InlineData(nameof(PasskeyController.BeginAuthentication), "passkey-auth")]
    [InlineData(nameof(PasskeyController.VerifyAuthentication), "passkey-auth")]
    [InlineData(nameof(PasskeyController.BeginSudoChallenge), "passkey-auth")]
    [InlineData(nameof(PasskeyController.SudoVerify), "passkey-auth")]
    public void PasskeyEndpoints_ShouldDeclareValidRegisteredRateLimitingPolicies(
        string methodName,
        string expectedPolicy
    )
    {
        var method = typeof(PasskeyController).GetMethod(methodName);
        method.Should().NotBeNull();

        var attr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        attr.Should().NotBeNull();
        attr!.PolicyName.Should().Be(expectedPolicy);

        // Verify the declared policy name is actually registered by RateLimitingConfiguration.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRateLimitingConfiguration(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        var rateOpts = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;

        var policyMapProp = typeof(RateLimiterOptions).GetProperty(
            "PolicyMap",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        policyMapProp.Should().NotBeNull();
        var policyMap = policyMapProp!.GetValue(rateOpts) as IDictionary;
        policyMap.Should().NotBeNull();
        policyMap!.Contains(expectedPolicy).Should().BeTrue();
    }
}
