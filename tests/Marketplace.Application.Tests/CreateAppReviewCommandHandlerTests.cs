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
/// CreateAppReviewCommand previously trusted a client-supplied TenantId AND UserId with zero
/// verification, letting any caller post a review attributed to any tenant/user of their
/// choosing. The handler now derives both from ICurrentUser and ignores the request body values
/// entirely for identity purposes.
/// </summary>
public sealed class CreateAppReviewCommandHandlerTests
{
    private readonly IAppReviewRepository _reviewRepo = Substitute.For<IAppReviewRepository>();
    private readonly IAppListingRepository _listingRepo = Substitute.For<IAppListingRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();

    private CreateAppReviewCommandHandler CreateHandler() =>
        new(_reviewRepo, _listingRepo, _currentUser, _uow, _eventPublisher);

    private static AppListing CreateListing() =>
        new()
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = Guid.NewGuid(),
            Name = "Reviewed App",
        };

    [Fact]
    public async Task Handle_ValidReview_UsesCallersOwnTenantAndUserId_IgnoringSpoofedRequestValues()
    {
        var listing = CreateListing();
        var realTenantId = Guid.NewGuid();
        var realUserId = Guid.NewGuid();
        var spoofedTenantId = Guid.NewGuid();
        var spoofedUserId = Guid.NewGuid();

        _currentUser.TenantId.Returns(realTenantId);
        _currentUser.Id.Returns(realUserId);
        _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
        _reviewRepo
            .GetByUserAndListingAsync(realUserId, listing.Id, Arg.Any<CancellationToken>())
            .Returns((AppReview?)null);
        _reviewRepo
            .CalculateRatingAsync(listing.Id, Arg.Any<CancellationToken>())
            .Returns((4.5m, 1));

        var command = new CreateAppReviewCommand(
            listing.Id,
            spoofedTenantId,
            spoofedUserId,
            5,
            "Great",
            "Loved it"
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _reviewRepo
            .Received(1)
            .AddAsync(
                Arg.Is<AppReview>(r => r.TenantId == realTenantId && r.UserId == realUserId),
                Arg.Any<CancellationToken>()
            );
        // Never even checked for a duplicate under the spoofed user id.
        await _reviewRepo
            .DidNotReceive()
            .GetByUserAndListingAsync(spoofedUserId, listing.Id, Arg.Any<CancellationToken>());
        await _eventPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<ReviewCreatedEvent>(e => e.TenantId == realTenantId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NoTenantContext_ReturnsForbidden_DoesNotCreateReview()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.Id.Returns(Guid.NewGuid());
        var command = new CreateAppReviewCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            5,
            "Title",
            "Content"
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _reviewRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppReview>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NoAuthenticatedUserId_ReturnsForbidden_DoesNotCreateReview()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.Id.Returns((Guid?)null);
        var command = new CreateAppReviewCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            5,
            "Title",
            "Content"
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _reviewRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppReview>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UserAlreadyReviewedListing_ReturnsConflict()
    {
        var listing = CreateListing();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(userId);
        _listingRepo.GetByIdAsync(listing.Id, Arg.Any<CancellationToken>()).Returns(listing);
        _reviewRepo
            .GetByUserAndListingAsync(userId, listing.Id, Arg.Any<CancellationToken>())
            .Returns(
                new AppReview
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    TenantId = tenantId,
                    UserId = userId,
                }
            );

        var command = new CreateAppReviewCommand(
            listing.Id,
            tenantId,
            userId,
            5,
            "Title",
            "Content"
        );

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _reviewRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppReview>(), Arg.Any<CancellationToken>());
    }
}
