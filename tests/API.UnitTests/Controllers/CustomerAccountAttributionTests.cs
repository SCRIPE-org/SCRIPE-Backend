using System.Reflection;
using AstraFlow.Assertions;
using Core.Infrastructure.Observability;
using Core.Infrastructure.Services;

namespace API.UnitTests.Controllers;

public sealed class CustomerAccountAttributionTests
{
    [Theory]
    [InlineData(
        typeof(AuditService),
        "DetectModuleFromEndpoint",
        "/api/v1/customer-accounts/current"
    )]
    [InlineData(typeof(AuditService), "DetectModuleFromEndpoint", "/api/customer-accounts")]
    [InlineData(typeof(AuditService), "DetectModuleFromEndpoint", "/api/v1/admins")]
    [InlineData(typeof(AuditService), "DetectModuleFromEntityType", "CustomerAccount")]
    [InlineData(typeof(AuditService), "DetectModuleFromEntityType", "User")]
    [InlineData(
        typeof(ObservabilityMiddleware),
        "DetectModule",
        "/api/v1/customer-accounts/current"
    )]
    public void CustomerTrafficIsAttributedToIdentity(Type owner, string method, string input)
    {
        var detector = owner.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!;
        var module = (string?)detector.Invoke(null, [input]);
        module.Should().Be("Identity");
    }
}
