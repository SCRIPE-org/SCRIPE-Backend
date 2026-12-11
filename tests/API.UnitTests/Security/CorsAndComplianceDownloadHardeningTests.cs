using System.Reflection;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dsr;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying CORS <c>Content-Disposition</c> exposure across Development and
/// Production policies, plus Compliance download endpoint rate limiting, no-store cache headers,
/// and FLS self-enforcement markers.
/// </summary>
public sealed class CorsAndComplianceDownloadHardeningTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", true)]
    [InlineData("Production", false)]
    public async Task AddCorsConfiguration_ExposesContentDispositionOnAllPolicies(
        string policyName,
        bool allowCredentials
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Cors:AllowedOrigins:0"] = "https://admin.scripe.org",
                    ["Cors:AllowCredentials"] = allowCredentials ? "true" : "false",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddCorsConfiguration(config);
        await using var sp = services.BuildServiceProvider();

        var provider = sp.GetRequiredService<ICorsPolicyProvider>();
        var ctx = new DefaultHttpContext();
        var policy = await provider.GetPolicyAsync(ctx, policyName);

        policy.Should().NotBeNull();
        policy!.ExposedHeaders.Should().Contain("Content-Disposition");
    }

    [Theory]
    [InlineData(
        typeof(ComplianceReportsController),
        nameof(ComplianceReportsController.DownloadReport)
    )]
    [InlineData(typeof(ComplianceDsrController), nameof(ComplianceDsrController.DownloadExport))]
    public void ComplianceDownloadEndpoints_EnforceExportHeavyRateLimitAndNoStoreCacheHeaders(
        Type controllerType,
        string methodName
    )
    {
        var method = controllerType.GetMethod(methodName);
        method.Should().NotBeNull();

        var rateLimitAttr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimitAttr.Should().NotBeNull();
        rateLimitAttr!.PolicyName.Should().Be("export-heavy");

        var cacheAttr = method!.GetCustomAttribute<ResponseCacheAttribute>();
        cacheAttr.Should().NotBeNull();
        cacheAttr!.NoStore.Should().BeTrue();
        cacheAttr.Location.Should().Be(ResponseCacheLocation.None);
    }

    [Fact]
    public async Task ComplianceDsrController_DownloadExport_SetsSelfEnforcedOnSuccess()
    {
        var dsrId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetDsrExportDownloadQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ReportFileDownload([1, 2, 3], "application/json", "dsr-export-enc.json")
                )
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-dsr").Returns(dsrId);

        var controller = new ComplianceDsrController(mediator, currentUser, idEnc)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.DownloadExport("enc-dsr", CancellationToken.None);

        result.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }
}
