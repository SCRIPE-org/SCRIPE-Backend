using System.Text;
using API.Filters;
using API.Middleware;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Middleware;

/// <summary>
/// The field-level-security ratchet on file responses — finding F-4.
///
/// WHAT THE FINDING WAS
/// --------------------
/// <c>FieldProjectionMiddleware</c> gated its entire projection on
/// <c>ContentType?.Contains("application/json")</c>, so <b>every file response in the product
/// bypassed field-level security</b> — every XLSX, CSV, PDF and download. A caller whose role
/// restricted a field still received that field in a spreadsheet.
///
/// WHY THIS IS A RATCHET AND NOT A FIX
/// -----------------------------------
/// The middleware enforces FLS by parsing the response body as JSON and deleting keys. It is
/// structurally incapable of doing that to a spreadsheet. So the content-type gate is not an
/// oversight to be widened — enforcement for a file response has to happen in the handler that
/// builds it, and closing the gap means changing every exporter in the product.
///
/// What this guard changes is that the gap is now <b>inventoried and frozen</b>. Existing
/// file-returning endpoints are listed; a NEW one that does not self-enforce throws outside
/// Production. Existing debt is visible, new debt is impossible.
///
/// PLACED HERE because this is the only test project that references <c>API.csproj</c> (the
/// controller status-mapping tests already live here for the same reason), and the guard needs no
/// Docker fixture.
/// </summary>
public sealed class FieldProjectionFileResponseGuardTests
{
    [Fact]
    public async Task UsesEndpointResourceNameForRestrictionsBeforePathFallback()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/person-profiles/person-id";
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(new ResourceAttribute("person-profiles")),
                displayName: "PersonProfiles.GetById"
            )
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>
            {
                ["person-profiles"] = ["DateOfBirth", "IsMinor"],
            }
        );

        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    "{\"dateOfBirth\":\"2009-01-01T00:00:00Z\",\"isMinor\":true,\"firstName\":\"Omar\"}"
                );
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            Env("Production")
        );

        await middleware.InvokeAsync(context, currentUser);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
        body.Should().NotContain("2009-01-01");
        body.Should().NotContain("\"isMinor\":true");
        body.Should().Contain("\"firstName\":\"Omar\"");
    }

    private static ICurrentUser PlainUser()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(false);
        // Empty: restrictions are supplied through HttpContext.Items below instead, which is the
        // middleware's OTHER documented source and the one that does not depend on the request path
        // resolving to a particular resource name.
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        return user;
    }

    private static IHostEnvironment Env(string name)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(name);
        return env;
    }

    /// <summary>
    /// Drives the middleware with a downstream handler that writes a response of the given content
    /// type and status.
    /// </summary>
    /// <param name="restrictedFields">
    /// Seeded into <c>HttpContext.Items["RestrictedFields"]</c> — the middleware's path-independent
    /// restriction source. Using the per-resource cache instead would make every test depend on
    /// GetResourceFromRoute deriving the exact key from the path, which is not what these tests are
    /// about.
    /// </param>
    private static async Task<Exception?> RunAsync(
        string path,
        string? contentType,
        string[] restrictedFields,
        string environmentName = "Development",
        int statusCode = 200,
        bool selfEnforced = false
    )
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        if (restrictedFields.Length > 0)
        {
            context.Items["RestrictedFields"] = new HashSet<string>(
                restrictedFields,
                StringComparer.OrdinalIgnoreCase
            );
        }

        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = statusCode;
                ctx.Response.ContentType = contentType;
                if (selfEnforced)
                {
                    ctx.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
                }
                await ctx.Response.Body.WriteAsync(new byte[] { 1, 2, 3 });
            },
            NullLogger<FieldProjectionMiddleware>.Instance,
            Env(environmentName)
        );

        try
        {
            await middleware.InvokeAsync(context, PlainUser());
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    // ── It fires ────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ANewUninventoriedFileEndpoint_ShouldThrowOutsideProduction()
    {
        // THE RATCHET. This is what stops the next exporter joining the gap silently.
        var ex = await RunAsync(
            "/api/v1/custom-fields/export",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            new[] { "salary" }
        );

        ex.Should().BeOfType<InvalidOperationException>();
        ex!.Message.Should().Contain("Field-level security was not applied");
        ex.Message.Should().Contain("/api/v1/custom-fields/export");
    }

    [Fact]
    public async Task TheThrownMessage_ShouldSayHowToFixIt_NotJustThatItIsBroken()
    {
        // A guard whose message only says "not allowed" gets silenced by whoever hits it. This one
        // has to name both correct routes out: enforce in the handler, or inventory it deliberately.
        var ex = await RunAsync("/api/v1/widgets/export", "text/csv", new[] { "salary" });

        ex!.Message.Should().Contain("inside the handler");
        ex.Message.Should().Contain("FileResponseEndpointsWithoutFieldSecurity");
    }

    [Theory]
    [InlineData("text/csv")]
    [InlineData("application/pdf")]
    [InlineData("application/octet-stream")]
    [InlineData("application/vnd.ms-excel")]
    public async Task EveryNonJsonContentType_ShouldTripTheGuard(string contentType)
    {
        var ex = await RunAsync("/api/v1/widgets/export", contentType, new[] { "salary" });

        ex.Should().BeOfType<InvalidOperationException>();
    }

    // ── It does not over-fire ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AJsonResponse_ShouldNotTripTheGuard()
    {
        // JSON is handled by the projection itself. (The body here is not valid JSON, which the
        // middleware tolerates by passing it through — that path is pre-existing behaviour.)
        var ex = await RunAsync("/api/v1/admins", "application/json", new[] { "salary" });

        ex.Should().BeNull();
    }

    [Fact]
    public async Task ACallerWithNoRestrictedFields_ShouldNotTripTheGuard()
    {
        // Nothing to enforce, so nothing was bypassed. Firing here would break every export for every
        // unrestricted admin, which is most of them.
        var ex = await RunAsync("/api/v1/widgets/export", "text/csv", Array.Empty<string>());

        ex.Should().BeNull();
    }

    [Fact]
    public async Task AnInventoriedEndpoint_ShouldNotThrow_EvenThoughItIsUnenforced()
    {
        // Raw media blob streaming carries no structured entity fields to filter.
        var ex = await RunAsync(
            "/api/v1/downloads/some/file.pdf",
            "application/pdf",
            new[] { "ipAddress" }
        );

        ex.Should().BeNull();
    }

    [Theory]
    [InlineData("/api/v1/compliance/dsr/123/download")]
    [InlineData("/api/v1/downloads/some/file.pdf")]
    public async Task EveryInventoriedEndpoint_ShouldBeRecognised(string path)
    {
        var ex = await RunAsync(path, "application/pdf", new[] { "salary" });

        ex.Should()
            .BeNull($"'{path}' is in the raw-blob/subject-scoped inventory and must not throw");
    }

    [Theory]
    [InlineData("/api/v1/audit/export")]
    [InlineData("/api/v1/dashboard/export/overview")]
    [InlineData("/api/v1/dashboard/export/analytics")]
    [InlineData("/api/v1/dashboard/export/security")]
    [InlineData("/api/v1/compliance/reports/456/download")]
    [InlineData("/api/v1/analytics/export")]
    [InlineData("/api/v1/analytics/generate-report")]
    [InlineData("/api/v1/invoices/789/pdf")]
    [InlineData("/api/v1/subscriptions/export")]
    [InlineData("/api/v1/tenants/abc/subscription/receipt")]
    public async Task GraduatedExports_RemovedFromAllowlist_ShouldThrowWhenNotSelfEnforced(
        string path
    )
    {
        var ex = await RunAsync(path, "text/csv", new[] { "ipAddress" });

        ex.Should().BeOfType<InvalidOperationException>();
    }

    [Theory]
    [InlineData("/api/v1/compliance/reports/456/download", "text/csv")]
    [InlineData("/api/v1/analytics/export", "text/csv")]
    [InlineData("/api/v1/analytics/generate-report", "application/pdf")]
    [InlineData("/api/v1/invoices/789/pdf", "application/pdf")]
    [InlineData("/api/v1/subscriptions/export", "text/csv")]
    [InlineData("/api/v1/tenants/abc/subscription/receipt", "application/pdf")]
    public async Task GraduatedExports_WhenSelfEnforced_ShouldPassMiddlewareCleanly(
        string path,
        string contentType
    )
    {
        var ex = await RunAsync(path, contentType, new[] { "title" }, selfEnforced: true);

        ex.Should().BeNull();
    }

    [Fact]
    public async Task AFailedResponse_ShouldNotTripTheGuard()
    {
        // A 4xx/5xx body is an error payload, not data, so there is nothing to strip from it.
        var ex = await RunAsync(
            "/api/v1/widgets/export",
            "text/csv",
            new[] { "salary" },
            statusCode: 500
        );

        ex.Should().BeNull();
    }

    [Fact]
    public async Task ABodylessResponse_ShouldNotTripTheGuard()
    {
        // A 204 has no content type and no fields.
        var ex = await RunAsync(
            "/api/v1/widgets/delete",
            contentType: null,
            new[] { "salary" },
            statusCode: 204
        );

        ex.Should().BeNull();
    }

    // ── Production degrades to logging ──────────────────────────────────────────────────────────

    [Fact]
    public async Task InProduction_ShouldLogRatherThanThrow()
    {
        // Deliberate asymmetry. Throwing here would take down a live export to report a gap that is
        // already inventoried; the strictness exists to stop NEW debt reaching Production at all.
        var ex = await RunAsync(
            "/api/v1/widgets/export",
            "text/csv",
            new[] { "salary" },
            environmentName: "Production"
        );

        ex.Should().BeNull();
    }

    [Fact]
    public async Task InStaging_ShouldStillThrow()
    {
        // Only Production is exempt. Staging is where an unenforced endpoint should be caught before
        // it ships, so it must behave like Development.
        var ex = await RunAsync(
            "/api/v1/widgets/export",
            "text/csv",
            new[] { "salary" },
            environmentName: "Staging"
        );

        ex.Should().BeOfType<InvalidOperationException>();
    }
}
