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
/// handler previously generated and committed a brand-new client_secret to OpenIddict's real
/// store -- and returned that PLAINTEXT secret to the caller -- before ever checking our own
/// tenant-filtered mirror table (which only gated the local masked-hint sync). These tests lock
/// in that the mirror-table check now gates the entire secret-rotation operation.
/// </summary>
public sealed class RegenerateOAuthSecretCommandHandlerTests
{
    private readonly IOpenIddictApplicationManager _applicationManager =
        Substitute.For<IOpenIddictApplicationManager>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOAuthApplicationRepository _repository =
        Substitute.For<IOAuthApplicationRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly RegenerateOAuthSecretCommandHandler _handler;

    private static readonly Guid AppId = Guid.NewGuid();

    public RegenerateOAuthSecretCommandHandlerTests()
    {
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _idEncryption.TryDecrypt("app-id").Returns(AppId);

        _handler = new RegenerateOAuthSecretCommandHandler(
            _applicationManager,
            _idEncryption,
            _l,
            _repository,
            _unitOfWork
        );
    }

    private static RegenerateOAuthSecretCommand BuildCommand() => new(Id: "app-id");

    [Fact]
    public async Task Handle_ForeignTenantOrNonexistentApplication_NeverTouchesOpenIddictStoreOrGeneratesASecret()
    {
        // Foreign-tenant and nonexistent both surface identically: our own repository's
        // GetByIdAsync is tenant-filtered and returns null for either case. Before the fix, the
        // handler would still have rotated ANY tenant's live client_secret on OpenIddict's
        // unfiltered store and handed the new plaintext secret back to this caller.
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
            .PopulateAsync(
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<object>(),
                Arg.Any<CancellationToken>()
            );
        await _applicationManager
            .DidNotReceive()
            .UpdateAsync(
                Arg.Any<object>(),
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>()
            );
        _repository.DidNotReceive().Update(Arg.Any<OAuthApplication>());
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
        _repository.DidNotReceive().Update(Arg.Any<OAuthApplication>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SameTenantConfidentialApplication_RotatesSecretAndReturnsNewPlaintextSecretOnce()
    {
        var customApp = new OAuthApplication
        {
            Id = AppId,
            DisplayName = "App",
            ClientId = "client-1",
            ClientSecretHash = "****OLDHASH",
        };
        var appHandle = new object();

        _repository.GetByIdAsync(AppId, Arg.Any<CancellationToken>()).Returns(customApp);
        _applicationManager
            .FindByIdAsync(AppId.ToString(), Arg.Any<CancellationToken>())
            .Returns(appHandle);
        _applicationManager
            .When(m =>
                m.PopulateAsync(
                    Arg.Any<OpenIddictApplicationDescriptor>(),
                    appHandle,
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci =>
            {
                var descriptor = ci.Arg<OpenIddictApplicationDescriptor>();
                descriptor.ClientId = customApp.ClientId;
                descriptor.ClientType = "confidential";
            });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ClientId.Should().Be("client-1");
        result.Value.NewClientSecret.Should().NotBeNullOrWhiteSpace();

        // The mirror table only ever stores a masked hint, never the real secret.
        customApp.ClientSecretHash.Should().Be($"****{result.Value.NewClientSecret[^8..]}");
        customApp.ClientSecretHash.Should().NotContain(result.Value.NewClientSecret);

        _repository.Received(1).Update(customApp);
        await _applicationManager
            .Received(1)
            .UpdateAsync(
                appHandle,
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
