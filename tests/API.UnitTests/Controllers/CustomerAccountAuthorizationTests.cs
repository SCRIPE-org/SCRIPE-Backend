using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using TestCommon.Authorization;

namespace API.UnitTests.Controllers;

public sealed class CustomerAccountAuthorizationTests
{
    [Theory]
    [InlineData("customer_account", "false", "valid", true)]
    [InlineData(RetiredIdentityContract.PrincipalType, "true", "valid", false)]
    [InlineData("user", "false", "valid", false)]
    [InlineData("customer_account", "true", "valid", false)]
    [InlineData("customer_account", "false", "impersonation", false)]
    [InlineData("customer_account", "false", "duplicate", false)]
    [InlineData("customer_account", "false", "plugin", false)]
    [InlineData("customer_account", "false", "missing", false)]
    [InlineData("customer_account", "false", "empty", false)]
    public async Task SelfServiceRequiresUnambiguousCustomerSession(
        string family,
        string user,
        string scenario,
        bool expected
    )
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddAuthorization()
            .AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>()
            .BuildServiceProvider();
        var claims = new List<Claim>
        {
            new("principal_type", family),
            new("operational_user", user),
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
        };
        if (scenario != "missing")
        {
            var tenantId = scenario == "empty" ? Guid.Empty : Guid.NewGuid();
            claims.Add(new Claim("tenantId", tenantId.ToString()));
        }
        if (scenario == "duplicate")
            claims.Add(new Claim("principal_type", "user"));
        if (scenario == "impersonation")
            claims.Add(new Claim("imp", "true"));
        if (scenario == "plugin")
            claims.Add(new Claim("plugin_token", "true"));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var endpoints = typeof(CustomerAccountAuthController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.IsDefined(typeof(AuthorizeAttribute), false))
            .Append(
                typeof(CustomerAccountsController).GetMethod(
                    nameof(CustomerAccountsController.GetCurrentCustomerAccount)
                )!
            )
            .Append(
                typeof(CustomerAccountSubscriptionsController).GetMethod(
                    nameof(CustomerAccountSubscriptionsController.SelfSubscribe)
                )!
            )
            .Append(
                typeof(CustomerAccountSubscriptionsController).GetMethod(
                    nameof(CustomerAccountSubscriptionsController.GetCurrentSubscription)
                )!
            )
            .Append(
                typeof(CustomerAccountSubscriptionsController).GetMethod(
                    nameof(CustomerAccountSubscriptionsController.CancelCurrentSubscription)
                )!
            );
        endpoints.Count().Should().Be(12);
        foreach (var endpoint in endpoints)
        {
            var policy = endpoint.GetCustomAttribute<CustomerAccountOnlyAttribute>()!.Policy!;
            var result = await authorization.AuthorizeAsync(principal, null, policy);
            result.Succeeded.Should().Be(expected);
        }
    }
}
