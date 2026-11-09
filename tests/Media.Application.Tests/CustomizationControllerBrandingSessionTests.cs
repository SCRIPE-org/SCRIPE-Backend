using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using API.Controllers;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Media.Application.Tests;

/// <summary>
/// Gap 2 (F-101): CustomizationController.ResolveTenantByDomain is the
/// pre-authentication branding endpoint a login page calls with no
/// Authorization header at all. Before this fix its LogoUrl/FaviconUrl were
/// raw storage paths the frontend had no way to fetch pre-auth (/api/files/*
/// is JWT-gated; DownloadsController.CreateSession requires [Authorize] +
/// medias.view). It now mints a download session server-side, going straight
/// to IDownloadService rather than through the ISender pipeline, because
/// AstraFlow's FeatureCheckBehavior rejects any IRequireFeature command (which
/// CreateDownloadSessionCommand is) from a tenant-less caller — every
/// anonymous visitor — before it would reach the handler.
/// </summary>
public sealed class CustomizationControllerBrandingSessionTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IDownloadService _downloadService = Substitute.For<IDownloadService>();
    private readonly CustomizationController _controller;

    public CustomizationControllerBrandingSessionTests()
    {
        _controller = new CustomizationController(
            _mediator,
            _idEncryption,
            _downloadService,
            Substitute.For<ILogger<CustomizationController>>()
        );
    }

    private static PublicTenantBrandingDto Branding(string? logoUrl, string? faviconUrl) =>
        new(
            TenantId: null,
            Name: "Acme",
            CompanyName: "Acme Inc",
            LogoUrl: logoUrl,
            FaviconUrl: faviconUrl,
            PrimaryColor: null,
            SecondaryColor: null,
            LoginHeadline: null,
            LoginSubtitle: null,
            IdentityProviderMode: "inherit"
        );

    [Fact]
    public async Task ResolveTenantByDomain_ReturnsWorkingSessionUrls_ForLogoAndFavicon()
    {
        // Arrange — no Authorization header is set up anywhere here; the
        // controller action is called exactly as an anonymous HTTP caller
        // would reach it (this action is [AllowAnonymous] — see the
        // attribute-presence assertion below).
        const string rawLogoPath = "/api/files/tenant-logos/ACME_logo.png";
        const string rawFaviconPath = "/api/files/tenant-logos/ACME_favicon.png";
        _mediator
            .Send(Arg.Any<ResolveTenantByDomainQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Branding(rawLogoPath, rawFaviconPath)));

        _downloadService
            .CreateDownloadSessionAsync(
                rawLogoPath,
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("logo-session-id");
        _downloadService
            .CreateDownloadSessionAsync(
                rawFaviconPath,
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("favicon-session-id");

        // Act
        var result = await _controller.ResolveTenantByDomain(
            domain: "acme.scripe.org",
            ct: CancellationToken.None
        );

        // Assert
        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var branding = ok.Value.Should().BeOfType<PublicTenantBrandingDto>().Subject;

        branding
            .LogoUrl.Should()
            .Be(
                "/api/v1/downloads/session/logo-session-id",
                "the frontend has no Authorization header pre-login and cannot use the raw storage path"
            );
        branding.FaviconUrl.Should().Be("/api/v1/downloads/session/favicon-session-id");

        // The mediator's command pipeline (FeatureCheckBehavior) rejects any
        // IRequireFeature request — which CreateDownloadSessionCommand is —
        // from a tenant-less caller, so the fix must not route through it.
        await _mediator
            .DidNotReceive()
            .Send(
                Arg.Any<Media.Application.Queries.CreateDownloadSessionCommand>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ResolveTenantByDomain_LeavesFieldsUntouched_WhenNoBrandingImagesAreSet()
    {
        _mediator
            .Send(Arg.Any<ResolveTenantByDomainQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Branding(null, null)));

        var result = await _controller.ResolveTenantByDomain(
            code: "ACME",
            ct: CancellationToken.None
        );

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var branding = ok.Value.Should().BeOfType<PublicTenantBrandingDto>().Subject;
        branding.LogoUrl.Should().BeNull();
        branding.FaviconUrl.Should().BeNull();
        await _downloadService
            .DidNotReceiveWithAnyArgs()
            .CreateDownloadSessionAsync(default!, default, default);
    }

    [Fact]
    public async Task ResolveTenantByDomain_FallsBackToTheRawUrl_WhenSessionMintingFails()
    {
        // A download-session subsystem hiccup must not take down the whole
        // pre-login branding response.
        const string rawLogoPath = "/api/files/tenant-logos/ACME_logo.png";
        _mediator
            .Send(Arg.Any<ResolveTenantByDomainQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(Branding(rawLogoPath, null)));
        _downloadService
            .CreateDownloadSessionAsync(
                rawLogoPath,
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromException<string>(new InvalidOperationException("cache unavailable"))
            );

        var result = await _controller.ResolveTenantByDomain(
            domain: "acme.scripe.org",
            ct: CancellationToken.None
        );

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var branding = ok.Value.Should().BeOfType<PublicTenantBrandingDto>().Subject;
        branding.LogoUrl.Should().Be(rawLogoPath);
    }

    [Fact]
    public void ResolveTenantByDomain_ShouldStayAnonymous()
    {
        var method = typeof(CustomizationController).GetMethod(
            nameof(CustomizationController.ResolveTenantByDomain)
        );
        method!
            .GetCustomAttribute<AllowAnonymousAttribute>()
            .Should()
            .NotBeNull("a pre-login visitor reaches this endpoint with no Authorization header");
    }
}
