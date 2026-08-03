using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.OAuthApplication;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using OpenIddict.Abstractions;

namespace Identity.Application.Tests;

/// <summary>
/// OpenIddict's own application store has no tenant column of its own (the tenant tag lives
/// only in an opaque JSON Properties blob, invisible to BaseDbContext's tenant filter), so
/// the handler previously mutated ANY tenant's live OAuth client (redirect URIs, PKCE, consent)
/// before ever checking our own tenant-filtered mirror table. These tests lock in that the
/// mirror-table check now gates the whole operation.
/// </summary>
public sealed class UpdateOAuthApplicationCommandHandlerTests
{
    private readonly IOpenIddictApplicationManager _applicationManager = Substitute.For<IOpenIddictApplicationManager>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOAuthApplicationRepository _repository = Substitute.For<IOAuthApplicationRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly UpdateOAuthApplicationCommandHandler _handler;

    private static readonly Guid AppId = Guid.NewGuid();

    public UpdateOAuthApplicationCommandHandlerTests()
    {
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _idEncryption.TryDecrypt("app-id").Returns(AppId);

        _handler = new UpdateOAuthApplicationCommandHandler(
            _applicationManager, _idEncryption, _l, _repository, _unitOfWork);
    }

    private static UpdateOAuthApplicationCommand BuildCommand() =>
        new(
            Id: "app-id",
            DisplayName: "Renamed",
            Protocol: null,
            SamlSpEntityId: null,
            SamlAcsUrl: null,
            SamlSpCertificate: null,
            RedirectUrisJson: null,
            PostLogoutRedirectUrisJson: null,
            AllowedScopes: null,
            AllowedGrantTypes: null,
            RequireConsent: null,
            RequirePkce: null,
            LogoUri: null,
            Description: null,
            AccessTokenLifetimeMinutes: null,
            RefreshTokenLifetimeDays: null
        );

    [Fact]
    public async Task Handle_ForeignTenantOrNonexistentApplication_NeverTouchesOpenIddictStore()
    {
        // Foreign-tenant and nonexistent both surface identically: our own repository's
        // GetByIdAsync is tenant-filtered and returns null for either case.
        _repository.GetByIdAsync(AppId, Arg.Any<CancellationToken>()).Returns((OAuthApplication?)null);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _applicationManager.DidNotReceive().FindByIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SameTenantApplication_ButMissingFromOpenIddictStore_ReturnsNotFound()
    {
        _repository.GetByIdAsync(AppId, Arg.Any<CancellationToken>())
            .Returns(new OAuthApplication { Id = AppId, DisplayName = "App", ClientId = "client-1" });
        _applicationManager.FindByIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns((object?)null);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
