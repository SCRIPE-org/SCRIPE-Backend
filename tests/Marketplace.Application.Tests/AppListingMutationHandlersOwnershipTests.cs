using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Covers the cross-developer/cross-tenant IDOR fix shared by all six AppListing-mutating
/// command handlers: <see cref="AppListing"/> has no TenantId of its own (ownership only
/// exists one hop away via DeveloperProfileId -&gt; DeveloperProfile.TenantId), so before this
/// fix any caller holding the generic applistings.update/delete permission could mutate,
/// reprice, publish, unpublish, feature, or delete *any other developer's* listing. Each
/// handler now delegates to <see cref="AppListingOwnershipGuard"/>; these tests verify the
/// wiring per-handler so a future edit that accidentally drops the check from just one handler
/// still fails its own dedicated test.
/// </summary>
public sealed class AppListingMutationHandlersOwnershipTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid CallerDeveloperProfileId = Guid.NewGuid();
    private static readonly Guid ForeignDeveloperProfileId = Guid.NewGuid();

    private static AppListing CreateListing(Guid developerProfileId) =>
        new()
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = developerProfileId,
            Name = "Existing App",
            Tagline = "Existing Tagline",
            Description = "Existing Description",
            IconUrl = "https://icons.test/old.png",
            Version = "1.0.0",
            IsPublished = false,
            IsFeatured = false,
        };

    private static ICurrentUser CreateOwningCurrentUser(IDeveloperProfileRepository devRepo)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantId);
        devRepo
            .GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(new DeveloperProfile { Id = CallerDeveloperProfileId, TenantId = TenantId });
        return currentUser;
    }

    public sealed class UpdateTests
    {
        private readonly IAppListingRepository _repo = Substitute.For<IAppListingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotPersist()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new UpdateAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);
            var command = new UpdateAppListingCommand(
                listing.Id,
                "Hijacked Name",
                "New Tagline",
                "New Desc",
                "https://icons.test/new.png",
                "9.9.9"
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            listing
                .Name.Should()
                .Be(
                    "Existing App",
                    "a non-owner must not be able to mutate another developer's listing"
                );
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new UpdateAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);
            var command = new UpdateAppListingCommand(
                listing.Id,
                "New Name",
                "New Tagline",
                "New Desc",
                "https://icons.test/new.png",
                "2.0.0"
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            listing.Name.Should().Be("New Name");
            await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_CallerHasNoTenantContext_ReturnsForbidden_WithoutQueryingDeveloperProfiles()
        {
            // Unlike CustomFields/Compliance's nullable-TenantId ownership guard, there is no
            // "global/shared row" bypass here -- DeveloperProfile.TenantId is a non-nullable
            // Guid, so a tenant-less caller can never legitimately own any app listing.
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns((Guid?)null);
            var handler = new UpdateAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);
            var command = new UpdateAppListingCommand(
                listing.Id,
                "Hijacked Name",
                "New Tagline",
                "New Desc",
                "https://icons.test/new.png",
                "9.9.9"
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            await _devRepo
                .DidNotReceive()
                .GetByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_CallerHasNoDeveloperProfileAtAll_ReturnsForbidden()
        {
            // The caller has a tenant context but has never registered as a developer at all --
            // distinct from owning a *different* listing (covered by the ForeignOwnedListing
            // test above).
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(TenantId);
            _devRepo
                .GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>())
                .Returns((DeveloperProfile?)null);
            var handler = new UpdateAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);
            var command = new UpdateAppListingCommand(
                listing.Id,
                "Hijacked Name",
                "New Tagline",
                "New Desc",
                "https://icons.test/new.png",
                "9.9.9"
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    public sealed class PublishTests
    {
        private readonly IAppListingRepository _repo = Substitute.For<IAppListingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
        private readonly IDomainEventPublisher _eventPublisher =
            Substitute.For<IDomainEventPublisher>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotPublish()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new PublishAppListingCommandHandler(
                _repo,
                _devRepo,
                currentUser,
                _uow,
                _eventPublisher
            );

            var result = await handler.Handle(
                new PublishAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            listing.IsPublished.Should().BeFalse();
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new PublishAppListingCommandHandler(
                _repo,
                _devRepo,
                currentUser,
                _uow,
                _eventPublisher
            );

            var result = await handler.Handle(
                new PublishAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            listing.IsPublished.Should().BeTrue();
        }
    }

    public sealed class UnpublishTests
    {
        private readonly IAppListingRepository _repo = Substitute.For<IAppListingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotUnpublish()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            listing.IsPublished = true;
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new UnpublishAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new UnpublishAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            listing
                .IsPublished.Should()
                .BeTrue("a non-owner must not be able to hide another developer's listing either");
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            listing.IsPublished = true;
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new UnpublishAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new UnpublishAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            listing.IsPublished.Should().BeFalse();
        }
    }

    public sealed class FeatureTests
    {
        private readonly IAppListingRepository _repo = Substitute.For<IAppListingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotFeature()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new FeatureAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new FeatureAppListingCommand(listing.Id, true),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            listing.IsFeatured.Should().BeFalse();
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new FeatureAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new FeatureAppListingCommand(listing.Id, true),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            listing.IsFeatured.Should().BeTrue();
        }
    }

    public sealed class DeleteTests
    {
        private readonly IAppListingRepository _repo = Substitute.For<IAppListingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotDelete()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new DeleteAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new DeleteAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            _repo.DidNotReceive().Delete(Arg.Any<AppListing>());
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            _repo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new DeleteAppListingCommandHandler(_repo, _devRepo, currentUser, _uow);

            var result = await handler.Handle(
                new DeleteAppListingCommand(listing.Id),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            _repo.Received(1).Delete(listing);
            await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    public sealed class SetPricingTests
    {
        private readonly IAppListingRepository _listingRepo =
            Substitute.For<IAppListingRepository>();
        private readonly IAppPricingRepository _pricingRepo =
            Substitute.For<IAppPricingRepository>();
        private readonly IDeveloperProfileRepository _devRepo =
            Substitute.For<IDeveloperProfileRepository>();
        private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

        [Fact]
        public async Task Handle_ForeignOwnedListing_ReturnsForbidden_DoesNotReprice()
        {
            var listing = CreateListing(ForeignDeveloperProfileId);
            _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new SetAppPricingCommandHandler(
                _listingRepo,
                _pricingRepo,
                _devRepo,
                currentUser,
                _uow
            );
            var command = new SetAppPricingCommand(
                listing.Id,
                PricingModel.PaidOnce,
                999m,
                "USD",
                0
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.Forbidden);
            await _pricingRepo
                .DidNotReceive()
                .AddAsync(Arg.Any<AppPricing>(), Arg.Any<CancellationToken>());
            await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_OwnListing_Succeeds()
        {
            var listing = CreateListing(CallerDeveloperProfileId);
            _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
            _pricingRepo
                .GetByListingIdAsync(listing.Id, Arg.Any<CancellationToken>())
                .Returns((AppPricing?)null);
            var currentUser = CreateOwningCurrentUser(_devRepo);
            var handler = new SetAppPricingCommandHandler(
                _listingRepo,
                _pricingRepo,
                _devRepo,
                currentUser,
                _uow
            );
            var command = new SetAppPricingCommand(
                listing.Id,
                PricingModel.PaidOnce,
                9.99m,
                "USD",
                0
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _pricingRepo
                .Received(1)
                .AddAsync(Arg.Any<AppPricing>(), Arg.Any<CancellationToken>());
        }
    }
}
