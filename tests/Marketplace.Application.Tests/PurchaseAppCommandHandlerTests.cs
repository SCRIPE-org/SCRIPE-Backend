using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// PurchaseAppCommand previously trusted a client-supplied TenantId for purchase/install
/// attribution -- the charged AmountPaid was already server-derived from AppPricing (safe), but
/// *who* gets credited for the purchase was fully attacker-controlled. The handler now derives
/// TenantId from ICurrentUser and ignores the request body value for attribution.
/// </summary>
public sealed class PurchaseAppCommandHandlerTests
{
    private readonly IAppPurchaseRepository _purchaseRepo =
        Substitute.For<IAppPurchaseRepository>();
    private readonly IAppListingRepository _listingRepo = Substitute.For<IAppListingRepository>();
    private readonly IAppPricingRepository _pricingRepo = Substitute.For<IAppPricingRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();

    private PurchaseAppCommandHandler CreateHandler() =>
        new(_purchaseRepo, _listingRepo, _pricingRepo, _currentUser, _uow, _eventPublisher);

    private static AppListing CreatePublishedListing() =>
        new()
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = Guid.NewGuid(),
            Name = "Purchasable App",
            IsPublished = true,
            TotalInstalls = 0,
            ActiveInstalls = 0,
        };

    [Fact]
    public async Task Handle_ValidPurchase_AttributesToCallersOwnTenant_IgnoringSpoofedTenantId()
    {
        var listing = CreatePublishedListing();
        var realTenantId = Guid.NewGuid();
        var spoofedTenantId = Guid.NewGuid();

        _currentUser.TenantId.Returns(realTenantId);
        _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
        _purchaseRepo
            .GetByTenantAndListingAsync(realTenantId, listing.Id, Arg.Any<CancellationToken>())
            .Returns((AppPurchase?)null);
        _pricingRepo
            .GetByListingIdAsync(listing.Id, Arg.Any<CancellationToken>())
            .Returns(
                new AppPricing
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    Price = 49.99m,
                    Currency = "USD",
                }
            );

        var command = new PurchaseAppCommand(listing.Id, spoofedTenantId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _purchaseRepo
            .Received(1)
            .AddAsync(
                Arg.Is<AppPurchase>(p => p.TenantId == realTenantId && p.AmountPaid == 49.99m),
                Arg.Any<CancellationToken>()
            );
        // Never even checked the spoofed tenant for an existing purchase.
        await _purchaseRepo
            .DidNotReceive()
            .GetByTenantAndListingAsync(spoofedTenantId, listing.Id, Arg.Any<CancellationToken>());
        listing.TotalInstalls.Should().Be(1);
        listing.ActiveInstalls.Should().Be(1);
        await _eventPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<AppPurchasedEvent>(e => e.TenantId == realTenantId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NoTenantContext_ReturnsForbidden_DoesNotPurchase()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new PurchaseAppCommand(Guid.NewGuid(), Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _purchaseRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppPurchase>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CallersTenantAlreadyPurchased_ReturnsConflict_EvenIfSpoofedTenantHasNot()
    {
        var listing = CreatePublishedListing();
        var realTenantId = Guid.NewGuid();
        var spoofedTenantId = Guid.NewGuid();

        _currentUser.TenantId.Returns(realTenantId);
        _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
        _purchaseRepo
            .GetByTenantAndListingAsync(realTenantId, listing.Id, Arg.Any<CancellationToken>())
            .Returns(
                new AppPurchase
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    TenantId = realTenantId,
                }
            );

        var command = new PurchaseAppCommand(listing.Id, spoofedTenantId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _purchaseRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppPurchase>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnpublishedListing_ReturnsValidationError()
    {
        var listing = CreatePublishedListing();
        listing.IsPublished = false;
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);

        var result = await CreateHandler()
            .Handle(new PurchaseAppCommand(listing.Id, Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
