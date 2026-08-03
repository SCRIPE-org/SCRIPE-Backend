using System.Reflection;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using FluentAssertions;
using global::Media.Application.Queries;
using Microsoft.AspNetCore.Authorization;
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
/// </summary>
public sealed class DownloadsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly DownloadsController _controller;

    public DownloadsControllerTests()
    {
        _controller = new DownloadsController(_mediator, Substitute.For<ILogger<DownloadsController>>());
    }

    [Fact]
    public async Task CreateSession_ShouldReturnNotFound_WhenCallerCannotAccessTheFile()
    {
        _mediator.Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.txt", "text/plain", 10, DateTime.UtcNow, "\"etag\""));
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>())
            .Returns(false);
        // Configured so that, pre-fix, the code proceeding past the missing check
        // demonstrates the real defect (a session is minted) rather than an
        // incidental NullReferenceException from an unconfigured mock.
        _mediator.Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("leaked-session-for-inaccessible-file"));

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("some/other-tenants-file.png"), CancellationToken.None);

        // Bare NotFoundResult, matching Download()'s own pattern exactly -- a file
        // that doesn't exist and a file the caller can't access must be genuinely
        // indistinguishable responses, or the fix just relocates the existence
        // oracle instead of closing it.
        result.Should().BeOfType<NotFoundResult>();
        await _mediator.DidNotReceive().Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateSession_ShouldCreateSession_WhenCallerCanAccessTheFile()
    {
        _mediator.Send(Arg.Any<GetDownloadInfoQuery>(), Arg.Any<CancellationToken>())
            .Returns(new DownloadInfo("f.txt", "text/plain", 10, DateTime.UtcNow, "\"etag\""));
        _mediator.Send(Arg.Any<CanAccessFileQuery>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _mediator.Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("session-123"));

        var result = await _controller.CreateSession(
            new CreateDownloadSessionRequest("own-tenant-file.png"), CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        await _mediator.Received(1).Send(Arg.Any<CreateDownloadSessionCommand>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// CreateSession used to carry only the controller's bare class-level [Authorize] --
    /// resolving to "any authenticated principal" with no permission check -- unlike its
    /// sibling Download, which requires medias.view. Since a minted session is redeemable
    /// via the [AllowAnonymous] DownloadBySession action, that gap let any authenticated
    /// caller (regardless of medias.view) fully bypass Download's permission gate one
    /// route over. This is enforced by the ASP.NET Core authorization filter pipeline, not
    /// by the controller method body, so it must be asserted via the attribute itself.
    /// </summary>
    [Fact]
    public void CreateSession_ShouldRequireMediasViewPermission_MatchingDownload()
    {
        var createSessionMethod = typeof(DownloadsController).GetMethod(nameof(DownloadsController.CreateSession));
        var downloadMethod = typeof(DownloadsController).GetMethod(nameof(DownloadsController.Download));

        var createSessionPermission = createSessionMethod!.GetCustomAttribute<PermissionRequiredAttribute>();
        var downloadPermission = downloadMethod!.GetCustomAttribute<PermissionRequiredAttribute>();

        createSessionPermission.Should().NotBeNull("CreateSession must require the same permission as Download");
        createSessionPermission!.Permission.Should().Be(downloadPermission!.Permission);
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
        var createSessionMethod = controllerType.GetMethod(nameof(DownloadsController.CreateSession));
        var downloadBySessionMethod = controllerType.GetMethod(nameof(DownloadsController.DownloadBySession));

        controllerType.GetCustomAttribute<AuthorizeAttribute>()
            .Should().NotBeNull("the controller's class-level [Authorize] is what actually gates CreateSession");
        createSessionMethod!.GetCustomAttribute<AllowAnonymousAttribute>()
            .Should().BeNull("removing/weakening CreateSession's auth requirement would let any " +
                "authenticated-or-not caller mint a session for an arbitrary file path");
        downloadBySessionMethod!.GetCustomAttribute<AllowAnonymousAttribute>()
            .Should().NotBeNull("DownloadBySession redeems an already-minted session and must stay anonymous");
    }
}
