using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace API.UnitTests.Controllers;

public sealed class CustomerAccountRouteContractTests
{
    [Fact]
    public void CustomerAccountEndpoints_PreserveEveryApprovedMethodAndPath()
    {
        string[] expected =
        [
            "DELETE /api/v1/auth/customer-account/external-logins/{externalLoginId}",
            "DELETE /api/v1/customer-accounts/current/app-grants/{authorizationId}",
            "DELETE /api/v1/customer-accounts/{id}",
            "GET /api/v1/auth/customer-account/external-logins",
            "GET /api/v1/auth/customer-account/password-policy",
            "GET /api/v1/customer-accounts",
            "GET /api/v1/customer-accounts/current",
            "GET /api/v1/customer-accounts/current/app-grants",
            "GET /api/v1/customer-accounts/{id}",
            "PATCH /api/v1/customer-accounts/{id}/active",
            "POST /api/v1/auth/customer-account/2fa/confirm",
            "POST /api/v1/auth/customer-account/2fa/disable",
            "POST /api/v1/auth/customer-account/2fa/enable",
            "POST /api/v1/auth/customer-account/2fa/verify",
            "POST /api/v1/auth/customer-account/change-password",
            "POST /api/v1/auth/customer-account/external-logins/link",
            "POST /api/v1/auth/customer-account/force-change-password",
            "POST /api/v1/auth/customer-account/login",
            "POST /api/v1/auth/customer-account/login/{provider}",
            "POST /api/v1/auth/customer-account/logout",
            "POST /api/v1/auth/customer-account/refresh",
            "POST /api/v1/auth/customer-account/register",
            "POST /api/v1/auth/customer-account/request-password-reset",
            "POST /api/v1/auth/customer-account/resend-email-verification",
            "POST /api/v1/auth/customer-account/resend-phone-verification",
            "POST /api/v1/auth/customer-account/reset-password",
            "POST /api/v1/auth/customer-account/send-email-verification",
            "POST /api/v1/auth/customer-account/send-phone-verification",
            "POST /api/v1/auth/customer-account/verify-email",
            "POST /api/v1/auth/customer-account/verify-phone",
            "POST /api/v1/customer-accounts/bulk/activate",
            "POST /api/v1/customer-accounts/bulk/activate-all",
            "POST /api/v1/customer-accounts/bulk/deactivate",
            "POST /api/v1/customer-accounts/bulk/deactivate-all",
            "POST /api/v1/customer-accounts/bulk/delete",
            "POST /api/v1/customer-accounts/bulk/delete-all",
            "POST /api/v1/customer-accounts/{id}/unlock",
            "PUT /api/v1/customer-accounts/{id}",
        ];

        var actual = Routes(typeof(CustomerAccountAuthController))
            .Concat(Routes(typeof(CustomerAccountsController)))
            .Order(StringComparer.Ordinal)
            .ToArray();

        actual.Length.Should().Be(expected.Length);
        for (var index = 0; index < expected.Length; index++)
        {
            actual[index].Should().Be(expected[index]);
        }
    }

    private static IEnumerable<string> Routes(Type controller)
    {
        var prefix = controller.GetCustomAttributes<RouteAttribute>().Single().Template;
        var path = prefix.Replace("{version:apiVersion}", "1", StringComparison.Ordinal);
        return controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributes<HttpMethodAttribute>())
            .SelectMany(attribute =>
                attribute.HttpMethods.Select(verb =>
                    $"{verb} /{path}/{attribute.Template}".TrimEnd('/')
                )
            );
    }
}
