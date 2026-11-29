using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Media.Application.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for protected media downloads. A protected-media bypass is a named security
/// stop condition for this programme, and this controller is the bypass's natural home: uploads
/// are stored flat as <c>{guid}.{ext}</c>, so before the <c>medias.view</c> gate existed,
/// possession of a path -- from a shared link, a log line, or a forwarded URL -- was full
/// authorization, routing around the properly gated media endpoints.
///
/// <para>
/// <b>Why the coverage is re-stated here rather than left where it was.</b>
/// <c>Media.Application.Tests.DownloadsControllerTests</c> already contains genuine
/// <c>medias.view</c> refusal tests. They are not visible to the completeness gate, which can only
/// count claims declared in this assembly -- and more importantly, this controller carries the one
/// authorization shape in the codebase the gate would otherwise never see tested: the permission
/// is read in a private helper while the refusal is returned from two separate actions. That is
/// the shape a method-level scanner misses, so it is worth pinning where the gate can see it.
/// </para>
///
/// <para>
/// <b>The gate here is a carve-out, not a plain permission check</b>, which makes both directions
/// load-bearing. Avatar and tenant-branding paths are viewable by any authenticated caller;
/// everything else needs <c>medias.view</c>. A test that only proved the refusal would pass
/// against a controller that refused every authenticated caller, breaking avatar rendering for
/// every role that starts with zero permissions -- so the low-trust path is asserted too.
/// </para>
/// </summary>
public sealed class MediaDownloadAuthorizationRefusalTests
{
    /// <summary>An ordinary upload: nothing about this path is low-trust, so the gate applies.</summary>
    private const string ProtectedPath =
        "api/files/documents/7f0d1c66-0000-0000-0000-000000000001.pdf";

    /// <summary>One of the three carved-out low-trust prefixes.</summary>
    private const string LowTrustPath =
        "api/files/profile-images/7f0d1c66-0000-0000-0000-000000000002.png";

    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly ISender _mediator = Substitute.For<ISender>();

    public MediaDownloadAuthorizationRefusalTests()
    {
        // Tenant access and file resolution both succeed, so the ONLY thing that can refuse below
        // is the permission gate. Configured deliberately rather than left at substitute defaults:
        // with CanAccessFileQuery returning false, every test here would 404 and pass whether or
        // not the permission gate existed at all.
        _mediator
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.pdf", "application/pdf", 10, DateTime.UtcNow, "\"etag\""));
    }

    // ── Download ────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DownloadsController),
        "medias.view gates protected media that is not a low-trust avatar or branding asset"
    )]
    public async Task Download_ShouldRefuse_WhenAnAuthenticatedCallerLacksMediasView()
    {
        // Authenticated, tenanted, and holding a plausible neighbouring media permission. Only
        // medias.view is absent, so the refusal is attributable to the gate and nothing else.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("medias.create", "medias.delete");

        var result = await BuildController(caller).Download(ProtectedPath, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();

        // And the refusal happened before anything was resolved about the file. A gate that ran
        // after the lookup would still return 403 while leaking existence through timing and logs.
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DownloadsController),
        "embedded low-trust media prefix inside protected documents path requires medias.view"
    )]
    public async Task Download_ShouldRefuse_WhenLowTrustSegmentIsEmbeddedInsideProtectedPath()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("medias.create");

        var result = await BuildController(caller)
            .Download(
                "api/files/documents/api/files/profile-images/secret.pdf",
                CancellationToken.None
            );

        result.Should().BeOfType<ForbidResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Download_ShouldReachPastTheGate_WithMediasView()
    {
        // Positive control: one permission is the entire difference.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("medias.view");

        var result = await BuildController(caller).Download(ProtectedPath, CancellationToken.None);

        result.Should().NotBeOfType<ForbidResult>();
        await _mediator
            .Received(1)
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Download_ShouldAllowALowTrustAvatarPath_WithoutMediasView()
    {
        // The other half of the carve-out. Without this, a controller that refused every
        // authenticated caller would satisfy the refusal test above while breaking avatar and
        // branding rendering for every role -- and both default roles start with no permissions.
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var result = await BuildController(caller).Download(LowTrustPath, CancellationToken.None);

        result.Should().NotBeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Download_ShouldStillRefuseAProtectedPath_ForASuperAdminWithoutMediasView()
    {
        // The Super Admin role confers no permissions in production: HasPermission is a plain
        // lookup in the permission set. A fake that conflated the two would let this pass and hide
        // the gate entirely for the most privileged caller in the system.
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);

        caller.IsSuperAdmin.Should().BeTrue();

        var result = await BuildController(caller).Download(ProtectedPath, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    // ── CreateSession: the same gate, a second entry point ──────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DownloadsController),
        "medias.view gates minting a download session token, matching the direct download path"
    )]
    public async Task CreateSession_ShouldRefuse_WhenAnAuthenticatedCallerLacksMediasView()
    {
        // Session minting is the more dangerous of the two: the token it returns is redeemable
        // later without authentication, so a gate present on Download but missing here would hand
        // an unprivileged caller an anonymous handle to protected media.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("medias.create", "medias.delete");

        var result = await BuildController(caller)
            .CreateSession(new CreateDownloadSessionRequest(ProtectedPath), CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>());
    }

    // ── Controller construction ─────────────────────────────────────────────────

    private DownloadsController BuildController(TestCommon.Authorization.FakeCurrentUser caller) =>
        new(_mediator, caller, NullLogger<DownloadsController>.Instance)
        {
            // Download() reads If-None-Match and Range straight off ControllerBase.Request, which
            // is null without a ControllerContext -- any test reaching past the gate would fail on
            // a NullReferenceException unrelated to what it asserts.
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
}
