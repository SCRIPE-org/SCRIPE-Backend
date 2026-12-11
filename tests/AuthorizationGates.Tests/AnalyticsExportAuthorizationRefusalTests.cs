using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Documents;
using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the analytics export. Export is the surface where an authorization mistake
/// is worst, because the output leaves the system: a bad permission check on a read endpoint leaks
/// one screen, while a bad one here produces a file the caller keeps.
///
/// <para>
/// This handler is also the only one covered in this folder whose authority questions go through
/// <c>IPermissionChecker</c> rather than <c>ICurrentUser</c> -- a snapshot of the same permission
/// set taken at construction. Worth pinning for that reason alone: it is a second, independent
/// path to the same decision, and a refusal test that only ever exercised <c>ICurrentUser</c>
/// would say nothing about it.
/// </para>
///
/// <para>
/// <b>Two refusals, deliberately different in kind, and both asserted apart.</b> Asking for
/// <i>another tenant's</i> export returns a masking <c>NotFound</c> -- so a caller cannot use the
/// response to learn that the tenant exists. Asking for the <i>platform-wide</i> export as a
/// tenant-scoped caller returns an explicit <c>Forbidden</c>, because there is nothing to mask:
/// the platform obviously exists. Conflating the two would be a real regression in the first case,
/// so each test names the code it expects rather than settling for "it failed".
/// </para>
/// </summary>
public sealed class AnalyticsExportAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly IAnalyticsSnapshotRepository _snapshots =
        Substitute.For<IAnalyticsSnapshotRepository>();
    private readonly IDocumentGenerationService _exporter =
        Substitute.For<IDocumentGenerationService>();

    public AnalyticsExportAuthorizationRefusalTests()
    {
        _exporter
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Core.Application.Common.Result.Success(
                    new GeneratedDocumentFile(Array.Empty<byte>(), "text/csv", "analytics.csv")
                )
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportAnalyticsCommandHandler),
        "exporting another tenant's analytics is refused, and masked as NotFound"
    )]
    public async Task Export_ShouldRefuse_ForATenantTheCallerCannotAccess()
    {
        var permissions = Substitute.For<IPermissionChecker>();
        permissions.CanAccessTenantAsync(TenantB, Arg.Any<CancellationToken>()).Returns(false);
        permissions.GetCurrentTenantId().Returns(TenantA);

        var result = await BuildHandler(permissions)
            .Handle(CommandFor(TenantB), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        // Masked deliberately: a Forbidden here would confirm the tenant exists to a caller who
        // has no business knowing. Pinning the code is what keeps a future "clearer error message"
        // from quietly turning this into an existence oracle.
        result.Error.Message.Should().Be("Tenant not found.");

        // And nothing was read. A refusal reached after the query would already have pulled another
        // tenant's rows into memory, which no status-code assertion can detect.
        await _snapshots
            .DidNotReceive()
            .GetByTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        _exporter.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportAnalyticsCommandHandler),
        "the platform-wide analytics export is refused for a tenant-scoped caller"
    )]
    public async Task Export_ShouldRefuse_ThePlatformWideExport_ForATenantScopedCaller()
    {
        // Omitting the tenant id is how the platform-wide export is requested. A tenant-scoped
        // caller must not be able to widen its own scope by leaving a field out -- the most
        // natural probe there is, and one a blanket-permissive caller could never fail.
        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns(TenantA);

        var result = await BuildHandler(permissions)
            .Handle(CommandFor(null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Analytics.PlatformWideForbidden");

        await _snapshots
            .DidNotReceive()
            .GetPlatformAggregatesAsync(
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Export_ShouldReachPastTheGate_ForTheCallersOwnTenant()
    {
        // Positive control for the first refusal: same handler, same shape, one answer flipped.
        var permissions = Substitute.For<IPermissionChecker>();
        permissions.CanAccessTenantAsync(TenantA, Arg.Any<CancellationToken>()).Returns(true);
        permissions.GetCurrentTenantId().Returns(TenantA);

        await BuildHandler(permissions).Handle(CommandFor(TenantA), CancellationToken.None);

        // The observable proof that the gate was passed: the handler went on to read the tenant's
        // snapshots. Asserting on the returned bytes instead would be asserting about the export
        // service substitute, not about authorization.
        await _snapshots
            .Received(1)
            .GetByTenantAsync(
                TenantA,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Export_ShouldReachPastTheGate_ForThePlatformWideExport_ByAPlatformCaller()
    {
        // Positive control for the second refusal. A platform caller has no current tenant, so the
        // platform-wide branch is open to it -- without this, a gate rewritten to refuse the
        // platform export unconditionally would pass every other test here.
        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns((Guid?)null);

        await BuildHandler(permissions).Handle(CommandFor(null), CancellationToken.None);

        await _snapshots
            .Received(1)
            .GetPlatformAggregatesAsync(
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── Handler construction ────────────────────────────────────────────────────

    private static ExportAnalyticsCommand CommandFor(Guid? tenantId) =>
        new(
            Format: "csv",
            From: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            To: new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc),
            TenantId: tenantId,
            IncludeMrrMovement: false,
            IncludeCohort: false,
            IncludeHealth: false,
            IncludeForecast: false
        );

    private ExportAnalyticsCommandHandler BuildHandler(IPermissionChecker permissions) =>
        new(
            _snapshots,
            _exporter,
            // The gate reads nothing off ICurrentUser -- only the export's "generated by" label --
            // so a deny-by-default caller is exactly right here: it proves the decision really is
            // being taken through IPermissionChecker and not incidentally through the user.
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            Substitute.For<IIdEncryptionService>(),
            permissions
        );
}
