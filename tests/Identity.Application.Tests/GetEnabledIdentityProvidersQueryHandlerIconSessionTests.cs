using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Queries.IdentityProvider;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// GetEnabledIdentityProvidersQueryHandler is served anonymously (see
/// OidcClientController.GetUserProviders/GetCustomerAccountProviders, both
/// [AllowAnonymous]) to populate the pre-login SSO button row. Before this
/// fix, IconUrl was the raw stored path — unusable pre-auth since
/// /api/files/* and DownloadsController.CreateSession both require
/// [Authorize] — so the frontend silently fell back to a generic brand-guess
/// icon for every tenant. It now mints a download session the same way
/// CustomizationController does for LogoUrl/FaviconUrl, via the shared
/// DownloadSessionUrlResolver.
/// </summary>
public sealed class GetEnabledIdentityProvidersQueryHandlerIconSessionTests
{
    private readonly IIdentityProviderRepository _idpRepository =
        Substitute.For<IIdentityProviderRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IDownloadService _downloadService = Substitute.For<IDownloadService>();
    private readonly GetEnabledIdentityProvidersQueryHandler _handler;

    public GetEnabledIdentityProvidersQueryHandlerIconSessionTests()
    {
        _handler = new GetEnabledIdentityProvidersQueryHandler(
            _idpRepository,
            _idEncryption,
            _downloadService,
            Substitute.For<ILogger<GetEnabledIdentityProvidersQueryHandler>>()
        );
    }

    private static IdentityProvider Provider(string slug, string? iconUrl) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = slug,
            Slug = slug,
            Protocol = "oidc",
            IconUrl = iconUrl,
            DisplayOrder = 0,
        };

    [Fact]
    public async Task Handle_ReturnsWorkingSessionUrl_ForProviderIcon()
    {
        // Arrange — no Authorization header is set up anywhere here; this
        // query is reached exactly as OidcClientController's [AllowAnonymous]
        // actions reach it.
        const string rawIconPath = "/api/files/idp-icons/okta_icon.png";
        var provider = Provider("okta-prod", rawIconPath);
        _idpRepository
            .GetEnabledForOperationalUsersAsync(null, "inherit", Arg.Any<CancellationToken>())
            .Returns(new[] { provider });
        _idEncryption.Encrypt(provider.Id).Returns("encrypted-id");
        _downloadService
            .CreateDownloadSessionAsync(
                rawIconPath,
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("icon-session-id");

        // Act
        var result = await _handler.Handle(
            new GetEnabledIdentityProvidersQuery(TenantId: null, IsOperationalUserFlow: true),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var dto = result.Value.Should().ContainSingle().Subject;
        dto.IconUrl.Should()
            .Be(
                "/api/v1/downloads/session/icon-session-id",
                "the frontend has no Authorization header pre-login and cannot use the raw storage path"
            );
    }

    [Fact]
    public async Task Handle_LeavesIconUrlNull_WhenProviderHasNoIcon()
    {
        var provider = Provider("google", iconUrl: null);
        _idpRepository
            .GetEnabledForCustomerAccountsAsync(null, "inherit", Arg.Any<CancellationToken>())
            .Returns(new[] { provider });
        _idEncryption.Encrypt(provider.Id).Returns("encrypted-id");

        var result = await _handler.Handle(
            new GetEnabledIdentityProvidersQuery(TenantId: null, IsOperationalUserFlow: false),
            CancellationToken.None
        );

        result.Value.Should().ContainSingle().Which.IconUrl.Should().BeNull();
        await _downloadService
            .DidNotReceiveWithAnyArgs()
            .CreateDownloadSessionAsync(default!, default, default);
    }

    [Fact]
    public async Task Handle_FallsBackToTheRawUrl_WhenSessionMintingFails()
    {
        // A download-session subsystem hiccup must not take down the whole
        // pre-login provider list.
        const string rawIconPath = "/api/files/idp-icons/azure_icon.png";
        var provider = Provider("azure-ad", rawIconPath);
        _idpRepository
            .GetEnabledForOperationalUsersAsync(null, "inherit", Arg.Any<CancellationToken>())
            .Returns(new[] { provider });
        _idEncryption.Encrypt(provider.Id).Returns("encrypted-id");
        _downloadService
            .CreateDownloadSessionAsync(
                rawIconPath,
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromException<string>(new InvalidOperationException("cache unavailable"))
            );

        var result = await _handler.Handle(
            new GetEnabledIdentityProvidersQuery(TenantId: null, IsOperationalUserFlow: true),
            CancellationToken.None
        );

        result.Value.Should().ContainSingle().Which.IconUrl.Should().Be(rawIconPath);
    }

    [Fact]
    public async Task Handle_LeavesAbsoluteIconUrlUntouched()
    {
        const string absoluteIconPath = "https://cdn.example.com/idp-icons/github.png";
        var provider = Provider("github", absoluteIconPath);
        _idpRepository
            .GetEnabledForOperationalUsersAsync(null, "inherit", Arg.Any<CancellationToken>())
            .Returns(new[] { provider });
        _idEncryption.Encrypt(provider.Id).Returns("encrypted-id");

        var result = await _handler.Handle(
            new GetEnabledIdentityProvidersQuery(TenantId: null, IsOperationalUserFlow: true),
            CancellationToken.None
        );

        result.Value.Should().ContainSingle().Which.IconUrl.Should().Be(absoluteIconPath);
        await _downloadService
            .DidNotReceiveWithAnyArgs()
            .CreateDownloadSessionAsync(default!, default, default);
    }
}
