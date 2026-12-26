using System.Reflection;
using API.Controllers;
using API.Extensions;
using API.Filters;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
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

    [Theory]
    [InlineData("compliance_dsr")]
    [InlineData("ComplianceDsr")]
    public async Task DownloadExport_JsonProjectionProtectsNestedSubjectFields(string resource)
    {
        var tenant = Guid.NewGuid();
        var id = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.EffectiveTenantId.Returns(tenant);
        user.HasPermission("compliance_dsr.view").Returns(true);
        user.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { [resource] = ["SubjectEmail", "RequesterNotes"] }
        );

        var repo = Substitute.For<IDataSubjectRequestRepository>();
        repo.GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(
                new DataSubjectRequest
                {
                    Id = id,
                    TenantId = tenant,
                    ExportDataJson =
                        """{"compliance":{"dataSubjectRequests":[{"subjectEmail":"private","requesterNotes":"private","status":"Completed"}]}}""",
                }
            );
        var handler = new GetDsrExportDownloadQueryHandler(repo, user);
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetDsrExportDownloadQuery>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                handler.Handle(call.Arg<GetDsrExportDownloadQuery>(), call.Arg<CancellationToken>())
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("encoded").Returns(id);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(
            new Endpoint(
                null,
                new EndpointMetadataCollection(
                    typeof(ComplianceDsrController).GetCustomAttribute<ResourceAttribute>()!
                ),
                nameof(ComplianceDsrController.DownloadExport)
            )
        );
        var controller = new ComplianceDsrController(sender, user, enc)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                var file = Assert.IsType<FileContentResult>(
                    await controller.DownloadExport("encoded", default)
                );
                ctx.Response.ContentType = file.ContentType;
                ctx.Response.ContentLength = file.FileContents.Length;
                await ctx.Response.Body.WriteAsync(file.FileContents);
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            Substitute.For<IHostEnvironment>()
        );

        await middleware.InvokeAsync(context, user);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();
        body.Should().Contain("Completed");
        body.Should().NotContain("private");
        context.Response.ContentLength.Should().Be(context.Response.Body.Length);
    }
}
