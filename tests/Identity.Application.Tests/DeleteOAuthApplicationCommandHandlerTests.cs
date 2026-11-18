using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.OAuthApplication;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using OpenIddict.Abstractions;

namespace Identity.Application.Tests;

/// <summary>
/// OpenIddict's own application store has no tenant column of its own (the tenant tag lives
/// only in an opaque JSON Properties blob, invisible to BaseDbContext's tenant filter), so the
/// handler previously fetched, revoked every authorization/token for, and permanently deleted
/// ANY tenant's live OAuth application before ever checking our own tenant-filtered mirror
/// table. These tests lock in that the mirror-table check now gates the whole operation.
/// </summary>
public sealed class DeleteOAuthApplicationCommandHandlerTests
{
    private readonly IOpenIddictApplicationManager _applicationManager =
        Substitute.For<IOpenIddictApplicationManager>();
    private readonly IOpenIddictAuthorizationManager _authorizationManager =
        Substitute.For<IOpenIddictAuthorizationManager>();
    private readonly IOpenIddictTokenManager _tokenManager =
        Substitute.For<IOpenIddictTokenManager>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOAuthApplicationRepository _repository =
        Substitute.For<IOAuthApplicationRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly DeleteOAuthApplicationCommandHandler _handler;

    private static readonly Guid AppId = Guid.NewGuid();

    public DeleteOAuthApplicationCommandHandlerTests()
    {
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _idEncryption.TryDecrypt("app-id").Returns(AppId);

        _handler = new DeleteOAuthApplicationCommandHandler(
            _applicationManager,
            _authorizationManager,
            _tokenManager,
            _idEncryption,
            _l,
            _repository,
            _unitOfWork
        );
    }

    private static DeleteOAuthApplicationCommand BuildCommand() => new(Id: "app-id");

    private static async IAsyncEnumerable<object> EmptyAsyncEnumerable()
    {
        await Task.CompletedTask;
        yield break;
    }

    [Fact]
    public async Task Handle_ForeignTenantOrNonexistentApplication_NeverTouchesOpenIddictStore()
    {
        // Foreign-tenant and nonexistent both surface identically: our own repository's
        // GetByIdAsync is tenant-filtered and returns null for either case. Before the fix, the
        // handler would still have called FindByIdAsync/DeleteAsync on OpenIddict's unfiltered
        // store and revoked authorizations/tokens for ANY tenant's application at this id.
        _repository
            .GetByIdAsync(AppId, Arg.Any<CancellationToken>())
            .Returns((OAuthApplication?)null);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _applicationManager
            .DidNotReceive()
            .FindByIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _applicationManager
            .DidNotReceive()
            .GetIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>());
        await _applicationManager
            .DidNotReceive()
            .DeleteAsync(Arg.Any<object>(), Arg.Any<CancellationToken>());
        await _authorizationManager
            .DidNotReceive()
            .DeleteAsync(Arg.Any<object>(), Arg.Any<CancellationToken>());
        await _tokenManager
            .DidNotReceive()
            .DeleteAsync(Arg.Any<object>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Delete(Arg.Any<OAuthApplication>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SameTenantApplication_ButMissingFromOpenIddictStore_ReturnsNotFound()
    {
        _repository
            .GetByIdAsync(AppId, Arg.Any<CancellationToken>())
            .Returns(
                new OAuthApplication
                {
                    Id = AppId,
                    DisplayName = "App",
                    ClientId = "client-1",
                }
            );
        _applicationManager
            .FindByIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns((object?)null);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        _repository.DidNotReceive().Delete(Arg.Any<OAuthApplication>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SameTenantApplication_RevokesAuthorizationsTokensAndDeletesBothStores()
    {
        var customApp = new OAuthApplication
        {
            Id = AppId,
            DisplayName = "App",
            ClientId = "client-1",
        };
        var appHandle = new object();

        _repository.GetByIdAsync(AppId, Arg.Any<CancellationToken>()).Returns(customApp);
        _applicationManager
            .FindByIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns(appHandle);
        _applicationManager
            .GetIdAsync(appHandle, Arg.Any<CancellationToken>())
            .Returns(AppId.ToString());
        _authorizationManager
            .FindByApplicationIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns(EmptyAsyncEnumerable());
        _tokenManager
            .FindByApplicationIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns(EmptyAsyncEnumerable());

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _applicationManager.Received(1).DeleteAsync(appHandle, Arg.Any<CancellationToken>());
        _repository.Received(1).Delete(customApp);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
