using AstraFlow.Assertions;
using AstraFlow.Mediator;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Core.Application.Tests;

/// <summary>
/// Empirical challenge tests for AstraFlow testing doubles and handler verification:
/// 1. AstraFlow.Testing Doubles: FakeSender fidelity, AssertSingleRequest, and error response scenarios.
/// 2. AstraFlow.Testing Doubles: FakePublisher fidelity, ShouldHavePublished, and SinglePublished.
/// 3. Integration verification with GuestExperienceCommandHandler and UpdateTenantPermissionsCommandHandler.
/// </summary>
public sealed class AstraFlowTestingDoublesTests
{
    // ══════════════════════════════════════════════════════════════════════
    // 1. FAKESENDER & ASSERTSINGLEREQUEST CHALLENGE
    // ══════════════════════════════════════════════════════════════════════

    public sealed record SampleCommand(string Value) : IRequest<Result<string>>;

    [Fact]
    public async Task FakeSender_AssertSingleRequest_ReturnsRequest_WhenExactlyOneSent()
    {
        var fakeSender = new FakeSender();
        fakeSender.RespondWith<SampleCommand, Result<string>>(Result.Success("ok"));

        var result = await fakeSender.Send(new SampleCommand("test-42"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("ok");

        var sent = fakeSender.AssertSingleRequest<SampleCommand>();
        sent.Should().NotBeNull();
        sent.Value.Should().Be("test-42");
    }

    [Fact]
    public void FakeSender_AssertSingleRequest_ThrowsTestingAssertionException_WhenNoneSent()
    {
        var fakeSender = new FakeSender();

        var act = () => fakeSender.AssertSingleRequest<SampleCommand>();

        act.Should()
            .Throw<AstraFlow.Testing.AstraFlowAssertionException>()
            .WithMessage("*Expected exactly one sent request of type*but found 0.*");
    }

    [Fact]
    public async Task FakeSender_AssertSingleRequest_Throws_WhenMultipleRequestsSent()
    {
        var fakeSender = new FakeSender();
        fakeSender.RespondWith<SampleCommand, Result<string>>(Result.Success("ok"));

        await fakeSender.Send(new SampleCommand("first"));
        await fakeSender.Send(new SampleCommand("second"));

        // SingleSent<T> from AstraFlow.Testing expects exactly one, throws or returns null
        var act = () => fakeSender.AssertSingleRequest<SampleCommand>();
        act.Should().Throw<Exception>();
    }

    [Fact]
    public async Task FakeSender_RespondWith_ErrorResult_ReturnsConfiguredFailure()
    {
        var fakeSender = new FakeSender();
        var expectedError = Error.Validation("Input.Invalid", "Invalid value supplied");
        fakeSender.RespondWith<SampleCommand, Result<string>>(
            Result.Failure<string>(expectedError)
        );

        var result = await fakeSender.Send(new SampleCommand("invalid"));

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Input.Invalid");
        result.Error.Message.Should().Be("Invalid value supplied");

        var sent = fakeSender.AssertSingleRequest<SampleCommand>();
        sent.Value.Should().Be("invalid");
    }

    [Fact]
    public async Task FakeSender_ThrowingFor_ThrowsConfiguredException()
    {
        var fakeSender = AstraFlowTestExtensions.ThrowingFor<SampleCommand, Result<string>>(
            new InvalidOperationException("Mediator transport failure")
        );

        var act = () => fakeSender.Send(new SampleCommand("fail"));

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("Mediator transport failure");

        fakeSender.Requests.Count(r => r.Request is SampleCommand).Should().Be(1);
    }

    // ══════════════════════════════════════════════════════════════════════
    // 2. FAKEPUBLISHER CHALLENGE
    // ══════════════════════════════════════════════════════════════════════

    public sealed record SampleDomainEvent(string EventName) : DomainEvent;

    [Fact]
    public async Task FakePublisher_ShouldHavePublished_Succeeds_WhenNotificationPublished()
    {
        var publisher = new FakePublisher();
        var notification = new DomainEventNotification<SampleDomainEvent>(
            new SampleDomainEvent("UserCreated")
        );

        await publisher.Publish(notification);

        publisher.Notifications.ShouldHavePublished<DomainEventNotification<SampleDomainEvent>>();
        var recorded = publisher.Notifications.SinglePublished<
            DomainEventNotification<SampleDomainEvent>
        >();
        recorded.Should().NotBeNull();
        var casted = (DomainEventNotification<SampleDomainEvent>)recorded.Notification;
        casted.Event.EventName.Should().Be("UserCreated");
    }

    [Fact]
    public void FakePublisher_ShouldHavePublished_Throws_WhenNotificationNotPublished()
    {
        var publisher = new FakePublisher();

        var act = () =>
            publisher.Notifications.ShouldHavePublished<
                DomainEventNotification<SampleDomainEvent>
            >();
        act.Should().Throw<Exception>();
    }

    [Fact]
    public async Task FakePublisher_SinglePublished_Throws_WhenMultiplePublished()
    {
        var publisher = new FakePublisher();
        await publisher.Publish(
            new DomainEventNotification<SampleDomainEvent>(new SampleDomainEvent("First"))
        );
        await publisher.Publish(
            new DomainEventNotification<SampleDomainEvent>(new SampleDomainEvent("Second"))
        );

        var act = () =>
            publisher.Notifications.SinglePublished<DomainEventNotification<SampleDomainEvent>>();
        act.Should().Throw<Exception>();
    }

    // ══════════════════════════════════════════════════════════════════════
    // 3. GUESTEXPERIENCE COMMAND HANDLER TESTS WITH FAKESENDER
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SendGuestLink_WhenGenerateGuestAccessFails_ReturnsFailureAndDoesNotSendEmail()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = tenantId,
            ReservationNumber = "RES-TEST-001",
            ResourceId = Guid.NewGuid(),
            RequestedStartUtc = DateTime.UtcNow.AddDays(1),
            RequestedEndUtc = DateTime.UtcNow.AddDays(1).AddHours(2),
        };
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = reservation.ResourceId,
            TenantId = tenantId,
            FacilityResourceProfileId = profileId,
            Name = "Resource 1",
        };

        var reservationRepo = Substitute.For<IReservationRepository>();
        reservationRepo
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        var resourceRepo = Substitute.For<ISchedulableResourceRepository>();
        resourceRepo
            .GetByIdAsync(reservation.ResourceId, Arg.Any<CancellationToken>())
            .Returns(resource);

        var contactReader = Substitute.For<IContactReader>();
        var emailSender = Substitute.For<IEmailSender>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-res-id").Returns(reservationId);

        var fakeSender = new FakeSender();
        var expectedError = Error.Validation(
            "Guest.ChannelDisabled",
            "Guest experience channel is disabled"
        );
        fakeSender.RespondWith<GenerateGuestAccessCommand, Result<GenerateGuestAccessResponse>>(
            Result.Failure<GenerateGuestAccessResponse>(expectedError)
        );

        var logger = Substitute.For<ILogger<SendGuestLinkCommandHandler>>();
        var localizer = Substitute.For<ILocalizer>();
        var scopeGuard = CreateAllowingVenueScopeGuard(tenantId, profileId, currentUser, localizer);

        var handler = new SendGuestLinkCommandHandler(
            fakeSender,
            reservationRepo,
            resourceRepo,
            scopeGuard,
            contactReader,
            emailSender,
            currentUser,
            idEncryption,
            logger,
            localizer
        );

        var command = new SendGuestLinkCommand("enc-res-id", "guest@example.com");
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Guest.ChannelDisabled");
        result.Error.Message.Should().Be("Guest experience channel is disabled");

        // Verify FakeSender accurately recorded GenerateGuestAccessCommand
        var sent = fakeSender.AssertSingleRequest<GenerateGuestAccessCommand>();
        sent.Should().NotBeNull();
        sent.EncryptedReservationId.Should().Be("enc-res-id");

        // Verify emailSender was NEVER called
        emailSender.DidNotReceive().ForRole(Arg.Any<Core.Domain.Enums.EmailSenderRole>());
    }

    [Fact]
    public async Task SendGuestLink_WhenReservationNotFound_DoesNotCallFakeSender()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();

        var reservationRepo = Substitute.For<IReservationRepository>();
        reservationRepo
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var contactReader = Substitute.For<IContactReader>();
        var emailSender = Substitute.For<IEmailSender>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-res-id").Returns(reservationId);

        var fakeSender = new FakeSender();
        var logger = Substitute.For<ILogger<SendGuestLinkCommandHandler>>();
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns("Reservation not found");
        var resourceRepo = Substitute.For<ISchedulableResourceRepository>();
        var scopeGuard = CreateAllowingVenueScopeGuard(
            tenantId,
            Guid.NewGuid(),
            currentUser,
            localizer
        );

        var handler = new SendGuestLinkCommandHandler(
            fakeSender,
            reservationRepo,
            resourceRepo,
            scopeGuard,
            contactReader,
            emailSender,
            currentUser,
            idEncryption,
            logger,
            localizer
        );

        var command = new SendGuestLinkCommand("enc-res-id", "guest@example.com");
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        // AssertSingleRequest MUST throw because 0 requests were sent
        var act = () => fakeSender.AssertSingleRequest<GenerateGuestAccessCommand>();
        act.Should()
            .Throw<AstraFlow.Testing.AstraFlowAssertionException>()
            .WithMessage("*Expected exactly one sent request of type*but found 0.*");

        fakeSender.AssertNoRequest<GenerateGuestAccessCommand>();
    }

    private static VenueOperationalScopeGuard CreateAllowingVenueScopeGuard(
        Guid tenantId,
        Guid profileId,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        profiles
            .GetByIdAsync(tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        tenantId,
                        "Resource",
                        true,
                        true,
                        1,
                        Guid.NewGuid(),
                        Guid.NewGuid()
                    )
                )
            );
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessAsync(
                tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return new VenueOperationalScopeGuard(currentUser, profiles, scopeResolver, localizer);
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4. IDENTITY UPDATE TENANT PERMISSIONS WITH FAKEPUBLISHER
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task UpdateTenantPermissions_WhenRejectedEarly_FakePublisherRecordsZeroNotifications()
    {
        var tenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("tenant-token").Returns(tenantId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(tenantId).Returns(false); // Tenantless/unauthorized caller

        var publisher = new FakePublisher();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var permissionRepo = Substitute.For<IPermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        var audit = Substitute.For<IAuditService>();
        var permCache = Substitute.For<IUserPermissionCache>();
        var localizer = Substitute.For<ILocalizer>();

        var handler = new UpdateTenantPermissionsCommandHandler(
            tenantRepo,
            permissionRepo,
            tenantPermRepo,
            rolePermRepo,
            idEncryption,
            unitOfWork,
            dataScope,
            currentUser,
            audit,
            permCache,
            publisher,
            localizer
        );

        var result = await handler.Handle(
            new UpdateTenantPermissionsCommand("tenant-token", []),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();

        // Verify FakePublisher received ZERO notifications
        publisher.Notifications.Count.Should().Be(0);

        var act = () =>
            publisher.Notifications.ShouldHavePublished<
                DomainEventNotification<TenantPermissionsChangedEvent>
            >();
        act.Should().Throw<Exception>();
    }
}
