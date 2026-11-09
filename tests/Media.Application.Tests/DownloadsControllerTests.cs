using System.Reflection;
using System.Security;
using API.Controllers;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Media.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Media.Application.Tests;

/// <summary>
/// DownloadsController.Download enforces tenant ownership via CanAccessFileQuery
/// (the global tenant DbContext filter denies rows outside the caller's tenant,
/// returning false; the controller maps that to 404, not 403, so the response
/// doesn't confirm the path exists). CreateSession -- the endpoint that mints a
/// session token later redeemable anonymously via DownloadBySession -- never called
/// CanAccessFileQuery at all: it only checked the file exists on disk via
/// GetDownloadInfoQuery/IDownloadService.GetDownloadInfoAsync (a pure filesystem
/// check with no tenant awareness). Any authenticated user of any tenant could
/// therefore learn whether an arbitrary guessed/leaked file path exists on the
/// server (200 + sessionId vs 404) for a file belonging to ANOTHER tenant --
/// exactly the existence-oracle Download's own doc comment says was deliberately
/// closed for that endpoint, reopened here.
///
/// (The anonymous DownloadBySession -> Download redemption path was independently
/// verified safe against actually serving another tenant's file content: with no
/// authenticated user, BaseDbContext.CurrentTenantId is null, and the tenant filter
/// `TenantId == null || TenantId == CurrentTenantId` only admits TenantId == null
/// rows -- so this is a narrower existence-oracle fix, not a content-disclosure P0.)
///
/// Also covers two later fixes to the same controller:
///  - CreateSession used to call the filesystem-touching GetDownloadInfoQuery
///    BEFORE CanAccessFileQuery, and nothing caught the SecurityException
///    DownloadService.GetFullPath throws for a handful of malformed path shapes
///    (embedded colon, leading \\ or //) -- an unhandled 500 for a trivially
///    simple caller-supplied input. Fixed by checking access first and wrapping
///    the filesystem-touching calls in both actions in a try/catch.
///  - medias.view used to gate ALL authenticated protected-media rendering with
///    no lower-trust tier, plausibly breaking avatar/branding display for any
///    authenticated user whose role lacks it (both default roles start with zero
///    permissions). Fixed by carving out a narrower bypass for avatar/branding
///    -class paths (CanBypassMediaViewPermission), while medias.view still gates
///    everything else exactly as before.
/// </summary>
public sealed class DownloadsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DownloadsController _controller;

    public DownloadsControllerTests()
    {
        // Default: an authenticated caller who holds medias.view -- the same
        // implicit assumption every pre-existing test in this file relied on
        // before CanBypassMediaViewPermission existed (the method body ran with
        // no permission check at all). Tests targeting the new permission logic
        // override these explicitly.
        _currentUser.IsAuthenticated.Returns(true);

        // The one permission this controller actually consults, named rather than Arg.Any. A
        // blanket permit answers true to permissions the controller never asks about, so a gate
        // rewritten to check the wrong string would still pass every test in this file -- the
        // failure mode the P-7 authorization harness exists to remove.
        _currentUser.HasPermission("medias.view").Returns(true);

        _controller = new DownloadsController(
            _mediator,
            _currentUser,
            Substitute.For<ILogger<DownloadsController>>()
        )
        {
            // Download() reads Request.Headers (If-None-Match / Range) directly off
            // ControllerBase.Request, which is HttpContext.Request -- null unless a
            // ControllerContext is attached. Every test that reaches that far into
            // Download() (as opposed to returning early via Forbid/NotFound) needs
            // this, or it fails with a NullReferenceException that has nothing to
            // do with the behavior under test.
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    [Fact]
    public async Task CreateSession_ShouldReturnNotFound_WhenCallerCannotAccessTheFile()
    {
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.txt", "text/plain", 10, DateTime.UtcNow, "\"etag\""));
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(false);
        // Configured so that, pre-fix, the code proceeding past the missing check
        // demonstrates the real defect (a session is minted) rather than an
        // incidental NullReferenceException from an unconfigured mock.
        _mediator
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("leaked-session-for-inaccessible-file"));

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("some/other-tenants-file.png"),
            CancellationToken.None
        );

        // Bare NotFoundResult, matching Download()'s own pattern exactly -- a file
        // that doesn't exist and a file the caller can't access must be genuinely
        // indistinguishable responses, or the fix just relocates the existence
        // oracle instead of closing it.
        result.Should().BeOfType<NotFoundResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateSession_ShouldCreateSession_WhenCallerCanAccessTheFile()
    {
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.txt", "text/plain", 10, DateTime.UtcNow, "\"etag\""));
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(true);
        _mediator
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("session-123"));

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("own-tenant-file.png"),
            CancellationToken.None
        );

        result.Should().BeOfType<OkObjectResult>();
        await _mediator
            .Received(1)
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Regression guard for Gap 2 (F-101): the fix for the anonymous pre-login
    /// branding case is CustomizationController minting a session server-side by
    /// calling IDownloadService directly — never by relaxing CreateSession's own
    /// auth requirement. CreateSession has no [AllowAnonymous] override, so it
    /// inherits the controller's class-level [Authorize]; an anonymous caller
    /// hitting POST .../downloads/session for an arbitrary file path must still
    /// be rejected by the ASP.NET Core authorization filter pipeline before the
    /// action body (and therefore CanAccessFileQuery) ever runs. Only
    /// DownloadBySession is deliberately [AllowAnonymous], as the redemption
    /// half of the session flow.
    /// </summary>
    [Fact]
    public void CreateSession_ShouldNotAllowAnonymous_UnlikeDownloadBySession()
    {
        var controllerType = typeof(DownloadsController);
        var createSessionMethod = controllerType.GetMethod(
            nameof(DownloadsController.CreateSession)
        );
        var downloadBySessionMethod = controllerType.GetMethod(
            nameof(DownloadsController.DownloadBySession)
        );

        controllerType
            .GetCustomAttribute<AuthorizeAttribute>()
            .Should()
            .NotBeNull(
                "the controller's class-level [Authorize] is what actually gates CreateSession"
            );
        createSessionMethod!
            .GetCustomAttribute<AllowAnonymousAttribute>()
            .Should()
            .BeNull(
                "removing/weakening CreateSession's auth requirement would let any "
                    + "authenticated-or-not caller mint a session for an arbitrary file path"
            );
        downloadBySessionMethod!
            .GetCustomAttribute<AllowAnonymousAttribute>()
            .Should()
            .NotBeNull(
                "DownloadBySession redeems an already-minted session and must stay anonymous"
            );
    }

    // ── Gap: CreateSession touched the filesystem before checking access ──

    [Fact]
    public async Task CreateSession_ShouldNotCallGetDownloadInfo_WhenCallerCannotAccessTheFile()
    {
        // The malformed-path 500 was reachable specifically because
        // GetDownloadInfoQuery (which resolves the path against the real
        // filesystem and can throw) used to run BEFORE CanAccessFileQuery. This
        // asserts the fix's ordering directly, not just the end-to-end result:
        // a caller who can't access the file must never reach the
        // filesystem-touching call at all.
        _mediator
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("a:b"),
            CancellationToken.None
        );

        result.Should().BeOfType<NotFoundResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateSession_ShouldReturnNotFound_NotThrow_WhenFilesystemResolutionThrows()
    {
        // Reproduces the real defect directly: DownloadService.GetFullPath throws
        // SecurityException for a handful of malformed path shapes (embedded
        // colon, leading \\ or //). CanAccessFileQuery is configured true here
        // specifically to isolate the try/catch itself from the ordering fix
        // covered by the test above -- this must not surface as an unhandled 500
        // regardless of how CanAccessFileQuery answers.
        _mediator
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns<DownloadInfo?>(_ =>
                throw new SecurityException("Rejected rooted or drive-qualified path.")
            );

        var act = async () =>
            await _controller.CreateSession(
                new CreateDownloadSessionRequest("a:b"),
                CancellationToken.None
            );

        await act.Should().NotThrowAsync();
        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("a:b"),
            CancellationToken.None
        );
        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Download_ShouldReturnNotFound_NotThrow_WhenFilesystemResolutionThrows()
    {
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns<DownloadInfo?>(_ =>
                throw new SecurityException("Rejected rooted or drive-qualified path.")
            );

        var act = async () => await _controller.Download("a:b", CancellationToken.None);

        await act.Should().NotThrowAsync();
        var result = await _controller.Download("a:b", CancellationToken.None);
        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Gap: medias.view had no lower-trust tier for avatar/branding assets ──

    [Fact]
    public async Task CreateSession_ShouldForbid_WhenCallerLacksMediasViewAndPathIsNotLowTrust()
    {
        _currentUser.HasPermission("medias.view").Returns(false);

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("api/files/documents/report.pdf"),
            CancellationToken.None
        );

        result.Should().BeOfType<ForbidResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("/api/files/profile-images/johndoe.webp")]
    [InlineData("/api/files/tenant-logos/acme_logo.png")]
    public async Task CreateSession_ShouldSucceed_WhenCallerLacksMediasViewButPathIsAvatarOrBranding(
        string filePath
    )
    {
        _currentUser.HasPermission("medias.view").Returns(false);
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.png", "image/png", 10, DateTime.UtcNow, "\"etag\""));
        _mediator
            .Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("session-abc"));

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest(filePath),
            CancellationToken.None
        );

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Download_ShouldForbid_WhenCallerLacksMediasViewAndPathIsNotLowTrust()
    {
        _currentUser.HasPermission("medias.view").Returns(false);

        var result = await _controller.Download(
            "api/files/documents/report.pdf",
            CancellationToken.None
        );

        result.Should().BeOfType<ForbidResult>();
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Download_ShouldSucceed_WhenCallerLacksMediasViewButPathIsAvatarOrBranding()
    {
        _currentUser.HasPermission("medias.view").Returns(false);
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                new DownloadInfo("johndoe.webp", "image/webp", 10, DateTime.UtcNow, "\"etag\"")
            );
        _mediator
            .Send(Arg.Any<GetFileStreamQuery>(), Arg.Any<CancellationToken>())
            .Returns(new MemoryStream([1, 2, 3]));

        var result = await _controller.Download(
            "/api/files/profile-images/johndoe.webp",
            CancellationToken.None
        );

        result.Should().BeOfType<FileStreamResult>();
    }

    [Fact]
    public async Task Download_ShouldBypassPermissionCheck_ForAnonymousCaller()
    {
        // Models the DownloadBySession -> Download() direct in-process call:
        // ASP.NET Core's authorization filter pipeline never runs for it, so no
        // [PermissionRequired]/[Authorize] attribute has ever gated this path --
        // CanAccessFileQuery's own tenant filter (mocked true here) is the real
        // enforcement. This must keep working exactly as before for a fully
        // anonymous caller requesting a non-low-trust, null-tenant path.
        _currentUser.IsAuthenticated.Returns(false);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>()).Returns(true);
        _mediator
            .Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("logo.png", "image/png", 10, DateTime.UtcNow, "\"etag\""));
        _mediator
            .Send(Arg.Any<GetFileStreamQuery>(), Arg.Any<CancellationToken>())
            .Returns(new MemoryStream([1, 2, 3]));

        var result = await _controller.Download(
            "some/system-wide-default.png",
            CancellationToken.None
        );

        result.Should().BeOfType<FileStreamResult>();
    }
}
