using System.Reflection;
using System.Text;
using API.Controllers;
using API.Filters;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Middleware;

/// <summary>
/// Verifies that <see cref="EndpointResourceResolver"/>, <see cref="FieldProjectionMiddleware"/>,
/// and <see cref="RestrictedFieldsAuthorizationFilter"/> union field-level security restrictions
/// across endpoints decorated with multiple <see cref="PermissionRequiredAttribute"/> resources
/// instead of silently dropping restrictions.
/// </summary>
public sealed class FieldProjectionMultiResourceFlsTests
{
    [Theory]
    [InlineData("compliance_dsr", "Resolution")]
    [InlineData("ComplianceDsr", "Resolution")]
    [InlineData("compliance_dsr", "StatusHistory.Notes")]
    public async Task DsrReview_RedactsBothCopiesOfResolution(string resource, string field)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(
            new Endpoint(
                null,
                new EndpointMetadataCollection(
                    new ResourceAttribute("compliance_dsr"),
                    new PermissionRequiredAttribute("compliance_dsr.view")
                ),
                "ComplianceDsr.GetDsrById"
            )
        );
        var user = Substitute.For<ICurrentUser>();
        user.RestrictedFields.Returns(
            new Dictionary<string, List<string>>
            {
                [resource] = [field],
                ["compliancedsr"] = ["subjectEmail"],
            }
        );
        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    """{"subjectEmail":"hidden","resolution":"hidden","statusHistory":[{"notes":"hidden","changedByUserId":"reviewer"}],"requesterNotes":"visible"}"""
                );
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            Substitute.For<IHostEnvironment>()
        );

        await middleware.InvokeAsync(context, user);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
        body.Should().NotContain("hidden");
        body.Should().Contain("reviewer");
        body.Should().Contain("visible");
    }

    [Fact]
    public async Task Inventory_ProjectsBothNamesWithoutAffectingOtherResources()
    {
        var user = Substitute.For<ICurrentUser>();
        user.RestrictedFields.Returns(
            new Dictionary<string, List<string>>
            {
                ["compliance_data_inventory"] = ["DataCategory", "IsExportable"],
                ["ComplianceDataInventory"] = ["IsAnonymizedOnErasure"],
                ["compliance_dsr"] = ["SubjectEmail"],
            }
        );

        var resolver = new Core.Application.Services.RestrictedFieldsResolver(user);
        var fields = await resolver.GetRestrictedFieldsAsync("compliance_data_inventory");
        fields
            .SetEquals([
                "DataCategory",
                "Category",
                "IsExportable",
                "IsIncludedInExport",
                "IsAnonymizedOnErasure",
                "IsErasable",
            ])
            .Should()
            .BeTrue();
    }

    [Fact]
    public void ResolveAll_ReturnsEveryDistinctPermissionResource_WithoutDroppingRestrictions()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/finance/analytics/summary";
        context.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(
                    new PermissionRequiredAttribute("finance.receivables.view"),
                    new PermissionRequiredAttribute("finance.payments.view")
                ),
                displayName: "FinanceAnalytics.GetSummary"
            )
        );

        var resources = EndpointResourceResolver.ResolveAll(context);

        resources.Should().BeEquivalentTo(["finance.receivables", "finance.payments"]);
    }

    [Fact]
    public void ResolveAll_ActionResourceOverridesClassResource_WhilePreservingPermissionResource()
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(
                    new ResourceAttribute("subscriptions"),
                    new ResourceAttribute("editions"),
                    new PermissionRequiredAttribute("editions.view")
                ),
                displayName: "Subscriptions.GetDowngradeImpact"
            )
        );

        var resources = EndpointResourceResolver.ResolveAll(context);

        resources.Should().BeEquivalentTo(["editions"]);
    }

    [Fact]
    public async Task FieldProjectionMiddleware_UnionsRestrictedFieldsAcrossMultiplePermissionResources()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/finance/analytics/summary";
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(
                    new PermissionRequiredAttribute("finance.receivables.view"),
                    new PermissionRequiredAttribute("finance.payments.view")
                ),
                displayName: "FinanceAnalytics.GetSummary"
            )
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>
            {
                ["finance.receivables"] = ["outstanding"],
                ["finance.payments"] = ["collected"],
            }
        );

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    "{\"commercialValue\":1000,\"collected\":800,\"outstanding\":200,\"currencyCode\":\"USD\"}"
                );
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            env
        );

        await middleware.InvokeAsync(context, currentUser);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
        body.Should().Contain("\"commercialValue\":1000");
        body.Should().Contain("\"collected\":null");
        body.Should().Contain("\"outstanding\":null");
        body.Should().Contain("\"currencyCode\":\"USD\"");
    }

    [Fact]
    public async Task RestrictedFieldsAuthorizationFilter_UnionsRestrictionsAcrossAllResolvedResources()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(
                    new PermissionRequiredAttribute("finance.receivables.view"),
                    new PermissionRequiredAttribute("finance.payments.view")
                ),
                displayName: "FinanceAnalytics.GetSummary"
            )
        );

        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("finance.receivables")
            .Returns(new HashSet<string>(["outstanding"], StringComparer.OrdinalIgnoreCase));
        resolver
            .GetRestrictedFieldsAsync("finance.payments")
            .Returns(new HashSet<string>(["collected"], StringComparer.OrdinalIgnoreCase));

        var filter = new RestrictedFieldsAuthorizationFilter(resolver);
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var authContext = new AuthorizationFilterContext(actionContext, []);

        await filter.OnAuthorizationAsync(authContext);

        httpContext.Items["RestrictedFields"].Should().BeOfType<HashSet<string>>();
        var combined = (HashSet<string>)httpContext.Items["RestrictedFields"]!;
        combined.Should().Contain("outstanding");
        combined.Should().Contain("collected");
    }

    [Fact]
    public void FinanceAnalyticsController_DeclaresBothReceivablesAndPaymentsPermissionAttributes()
    {
        var permissions = typeof(FinanceAnalyticsController)
            .GetCustomAttributes<PermissionRequiredAttribute>(inherit: true)
            .Select(a => a.Permission)
            .ToArray();

        permissions.Should().Contain("finance.receivables.view");
        permissions.Should().Contain("finance.payments.view");
    }
}
