using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// CreateAppListingCommandHandler previously only checked that the client-supplied
/// DeveloperProfileId *existed* (devRepo.GetByIdAsync), never that it belonged to the caller --
/// letting any caller publish a listing that appears to belong to another developer. These
/// tests cover the added ownership verification (developer.TenantId == currentUser.TenantId).
/// </summary>
public sealed class CreateAppListingCommandHandlerTests
{
    private readonly IAppListingRepository _listingRepo = Substitute.For<IAppListingRepository>();
    private readonly IDeveloperProfileRepository _devRepo =
        Substitute.For<IDeveloperProfileRepository>();
    private readonly IAppCategoryRepository _categoryRepo =
        Substitute.For<IAppCategoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

    private CreateAppListingCommandHandler CreateHandler() =>
        new(_listingRepo, _devRepo, _categoryRepo, _currentUser, _uow);

    private static CreateAppListingCommand BuildCommand(Guid developerProfileId) =>
        new(
            PluginId: Guid.NewGuid(),
            DeveloperProfileId: developerProfileId,
            Name: "New App",
            Tagline: "Tagline",
            Description: "Description",
            IconUrl: "https://icons.test/app.png",
            Version: "1.0.0",
            CategoryIds: null
        );

    [Fact]
    public async Task Handle_CallerOwnsDeveloperProfile_CreatesListing()
    {
        var tenantId = Guid.NewGuid();
        var developerProfileId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _devRepo
            .GetByIdAsync(developerProfileId, Arg.Any<CancellationToken>())
            .Returns(new DeveloperProfile { Id = developerProfileId, TenantId = tenantId });

        var result = await CreateHandler()
            .Handle(BuildCommand(developerProfileId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _listingRepo
            .Received(1)
            .AddAsync(
                Arg.Is<AppListing>(l => l.DeveloperProfileId == developerProfileId),
                Arg.Any<CancellationToken>()
            );
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeveloperProfileBelongsToAnotherTenant_ReturnsNotFound_DoesNotCreate()
    {
        // The DeveloperProfileId is real and exists -- it just belongs to a different tenant
        // than the caller. Before this fix, existence alone was sufficient to create the
        // listing under someone else's developer identity.
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var foreignDeveloperProfileId = Guid.NewGuid();
        _currentUser.TenantId.Returns(callerTenantId);
        _devRepo
            .GetByIdAsync(foreignDeveloperProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new DeveloperProfile { Id = foreignDeveloperProfileId, TenantId = foreignTenantId }
            );

        var result = await CreateHandler()
            .Handle(BuildCommand(foreignDeveloperProfileId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _listingRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppListing>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CallerHasNoTenantContext_ReturnsNotFound_DoesNotCreate()
    {
        var developerProfileId = Guid.NewGuid();
        _currentUser.TenantId.Returns((Guid?)null);
        _devRepo
            .GetByIdAsync(developerProfileId, Arg.Any<CancellationToken>())
            .Returns(new DeveloperProfile { Id = developerProfileId, TenantId = Guid.NewGuid() });

        var result = await CreateHandler()
            .Handle(BuildCommand(developerProfileId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _listingRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppListing>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeveloperProfileDoesNotExist_ReturnsNotFound()
    {
        var developerProfileId = Guid.NewGuid();
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _devRepo
            .GetByIdAsync(developerProfileId, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);

        var result = await CreateHandler()
            .Handle(BuildCommand(developerProfileId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }
}
