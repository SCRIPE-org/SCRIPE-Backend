using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Domain.Interfaces;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the three booking commands that allocate capacity. Booking double
/// allocation is a named security stop condition for this programme, and these handlers are where
/// the allocation happens, so the permission gate in front of each one is load-bearing rather than
/// decorative.
///
/// <para>
/// <b>Why these are worth a test even though they look trivial.</b> Each gate is a single
/// <c>HasPermission</c> line, and each handler's own doc comment cites decision D-21 -- authority
/// re-resolved from server context at execution, before any write, precisely because the
/// controller attribute is not considered sufficient for a write that allocates a shared resource.
/// A defence that exists specifically as a second line needs a test proving it is actually there;
/// otherwise the module has two nominal gates and one real one.
/// </para>
///
/// <para>
/// <b>The cross-permission cases are the substantive ones.</b> The three commands are gated on
/// three <i>different</i> permissions -- <c>reservations.create</c> to draft,
/// <c>booking-requests.create</c> to request, <c>booking-holds.create</c> to hold -- deliberately,
/// because each step commits more: a hold consumes capacity and a quota slot, a draft consumes
/// nothing. So a caller fully provisioned for one step must be refused the next. That distinction
/// is exactly what a blanket-permissive caller erases, and exactly what a gate copy-pasted between
/// three near-identical handlers would collapse. Writing these tests found the assumption that
/// draft and request share a permission to be wrong, which is the point.
/// </para>
/// </summary>
public sealed class BookingAuthorizationRefusalTests
{
    private const string ReservationsCreate = "reservations.create";
    private const string BookingRequestsCreate = "booking-requests.create";
    private const string BookingHoldsCreate = "booking-holds.create";
    private const string ReservationsConfirm = "reservations.confirm";
    private const string ReservationsCancel = "reservations.cancel";

    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Draft ───────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateBookingDraftCommandHandler),
        "reservations.create gates opening a booking draft"
    )]
    public async Task CreateBookingDraft_ShouldRefuse_WithoutReservationsCreate()
    {
        // A tenant context is present and every other booking permission is held, so nothing but
        // the missing reservations.create can explain a refusal.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("reservations.view", "reservations.update", BookingHoldsCreate);

        var result = await BuildDraftHandler(caller)
            .Handle(NewDraftCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.permissionDenied");
    }

    [Fact]
    public async Task CreateBookingDraft_ShouldReachPastTheGate_WithReservationsCreate()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsCreate);

        var result = await BuildDraftHandler(caller)
            .Handle(NewDraftCommand(), CancellationToken.None);

        // Past the gate the handler validates the resource against substitute repositories and
        // fails there instead. Asserting the absence of this specific refusal, not success --
        // asserting success would require standing up the whole booking graph and would test
        // something else entirely.
        result.Error?.Message.Should().NotBe("booking.permissionDenied");
    }

    [Fact]
    public async Task CreateBookingDraft_ShouldRefuse_WhenTheCallerHasNoTenantContext()
    {
        // The gate immediately above the permission gate, and a distinct refusal: a caller with the
        // permission but no tenant is refused as unauthenticated rather than forbidden. Pinning
        // both means neither refusal can stand in for the other if one is deleted.
        var caller = FakeCurrentUser.Authenticated().WithPermissions(ReservationsCreate);

        var result = await BuildDraftHandler(caller)
            .Handle(NewDraftCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    // ── Request ─────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(RequestBookingCommandHandler),
        "booking-requests.create gates promoting a draft into a formal request; reservations.create is not a substitute"
    )]
    public async Task RequestBooking_ShouldRefuse_ForACallerHoldingOnlyReservationsCreate()
    {
        // Three commands, three different permissions -- which is the single most valuable thing
        // to pin here, because all three gates are one line of near-identical code and a
        // copy-paste would collapse them into one. A caller fully provisioned to open drafts must
        // still be refused the transition to a formal request.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsCreate, "reservations.view", BookingHoldsCreate);

        var result = await BuildRequestHandler(caller)
            .Handle(new RequestBookingCommand(Guid.NewGuid().ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.permissionDenied");
    }

    [Fact]
    public async Task RequestBooking_ShouldReachPastTheGate_WithBookingRequestsCreate()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(BookingRequestsCreate);

        var result = await BuildRequestHandler(caller)
            .Handle(new RequestBookingCommand(Guid.NewGuid().ToString()), CancellationToken.None);

        result.Error?.Message.Should().NotBe("booking.permissionDenied");
    }

    // ── Hold: the cross-permission case ─────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateHoldCommandHandler),
        "booking-holds.create gates minting a hold, and reservations.create is not a substitute"
    )]
    public async Task CreateHold_ShouldRefuse_ForACallerHoldingOnlyReservationsCreate()
    {
        // A fully provisioned drafter of reservations. Minting a hold allocates capacity and
        // consumes a quota slot, which is why it needs its own permission -- and why this caller
        // must be refused despite being legitimately authorized for the adjacent operation.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(
                ReservationsCreate,
                BookingRequestsCreate,
                "reservations.view",
                "reservations.update"
            );

        var result = await BuildHoldHandler(caller)
            .Handle(
                new CreateHoldCommand(Guid.NewGuid().ToString(), "idem-key-1"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.permissionDenied");
    }

    [Fact]
    public async Task CreateHold_ShouldReachPastTheGate_WithBookingHoldsCreate()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(BookingHoldsCreate);

        var result = await BuildHoldHandler(caller)
            .Handle(
                new CreateHoldCommand(Guid.NewGuid().ToString(), "idem-key-2"),
                CancellationToken.None
            );

        result.Error?.Message.Should().NotBe("booking.permissionDenied");
    }

    // ── Confirm ─────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ConfirmReservationCommandHandler),
        "reservations.confirm gates confirming a held reservation"
    )]
    public async Task ConfirmReservation_ShouldRefuse_WithoutReservationsConfirm()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsCreate, BookingRequestsCreate, BookingHoldsCreate);

        var result = await BuildConfirmHandler(caller)
            .Handle(
                new ConfirmReservationCommand("enc-res-1", "idem-key-confirm", "enc-quote-1"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.permissionDenied");
    }

    [Fact]
    public async Task ConfirmReservation_ShouldReachPastTheGate_WithReservationsConfirm()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsConfirm);

        var result = await BuildConfirmHandler(caller)
            .Handle(
                new ConfirmReservationCommand("enc-res-1", "idem-key-confirm", "enc-quote-1"),
                CancellationToken.None
            );

        result.Error?.Message.Should().NotBe("booking.permissionDenied");
    }

    [Fact]
    public async Task ConfirmReservation_ShouldRefuse_WhenTheCallerHasNoTenantContext()
    {
        var caller = FakeCurrentUser.Authenticated().WithPermissions(ReservationsConfirm);

        var result = await BuildConfirmHandler(caller)
            .Handle(
                new ConfirmReservationCommand("enc-res-1", "idem-key-confirm", "enc-quote-1"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    // ── Confirm External Settlement ─────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ConfirmReservationExternalSettlementCommandHandler),
        "reservations.confirm gates external settlement confirmation"
    )]
    public async Task ConfirmExternalSettlement_ShouldRefuse_WithoutReservationsConfirm()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsCreate, BookingHoldsCreate, ReservationsCancel);

        var result = await BuildConfirmExternalSettlementHandler(caller)
            .Handle(
                new ConfirmReservationExternalSettlementCommand("enc-res-1", "EXT-REF-001"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.permissionDenied");
    }

    // ── Cancel ──────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CancelReservationCommandHandler),
        "reservations.cancel gates cancelling an eligible reservation"
    )]
    public async Task CancelReservation_ShouldRefuse_WithoutReservationsCancel()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(
                ReservationsCreate,
                BookingRequestsCreate,
                BookingHoldsCreate,
                ReservationsConfirm
            );

        var result = await BuildCancelHandler(caller)
            .Handle(
                new CancelReservationCommand(
                    "enc-res-1",
                    "idem-key-cancel",
                    "Customer requested cancellation"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("booking.changeOperationPermissionDenied");
    }

    [Fact]
    public async Task CancelReservation_ShouldReachPastTheGate_WithReservationsCancel()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReservationsCancel);

        var result = await BuildCancelHandler(caller)
            .Handle(
                new CancelReservationCommand(
                    "enc-res-1",
                    "idem-key-cancel",
                    "Customer requested cancellation"
                ),
                CancellationToken.None
            );

        result.Error?.Message.Should().NotBe("booking.changeOperationPermissionDenied");
    }

    [Fact]
    public async Task CancelReservation_ShouldRefuse_WhenTheCallerHasNoTenantContext()
    {
        var caller = FakeCurrentUser.Authenticated().WithPermissions(ReservationsCancel);

        var result = await BuildCancelHandler(caller)
            .Handle(
                new CancelReservationCommand(
                    "enc-res-1",
                    "idem-key-cancel",
                    "Customer requested cancellation"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    // ── Handler construction ────────────────────────────────────────────────────
    //
    // The permission gate is the second statement in each Handle, immediately after the tenant
    // check, so no collaborator is reached on the refusal path. Substitutes throughout; the
    // localizer and id encryption are this folder's shared passthrough doubles, so Error.Message
    // carries the localization key and the assertions can name the exact refusal.

    private static CreateBookingDraftCommand NewDraftCommand() =>
        new(
            ResourceId: Guid.NewGuid().ToString(),
            CustomerContactId: Guid.NewGuid().ToString(),
            BookerContactId: null,
            PayerContactId: null,
            RequestedStartUtc: new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc: new DateTime(2026, 9, 1, 11, 0, 0, DateTimeKind.Utc),
            Quantity: 1
        );

    private VenueOperationalScopeGuard ScopeGuard() =>
        new(
            Substitute.For<ICurrentUser>(),
            Substitute.For<IFacilityResourceProfileReader>(),
            Substitute.For<IOperationalScopeAccessResolver>(),
            _l
        );

    private CreateBookingDraftCommandHandler BuildDraftHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<ISchedulableResourceRepository>(),
            Substitute.For<IBookingStatusHistoryRepository>(),
            Substitute.For<IContactReader>(),
            _enc,
            Substitute.For<IVenueUnitOfWork>(),
            _l,
            caller,
            ScopeGuard(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IBookingIdempotencyRecordRepository>()
        );

    private RequestBookingCommandHandler BuildRequestHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<IBookingRequestRepository>(),
            Substitute.For<IBookingStatusHistoryRepository>(),
            _enc,
            Substitute.For<IVenueUnitOfWork>(),
            _l,
            caller,
            Substitute.For<ISchedulableResourceRepository>(),
            ScopeGuard()
        );

    private CreateHoldCommandHandler BuildHoldHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<IBookingRequestRepository>(),
            Substitute.For<IBookingHoldRepository>(),
            Substitute.For<IBookingIdempotencyRecordRepository>(),
            Substitute.For<IBookingStatusHistoryRepository>(),
            Substitute.For<ICapacityLedgerEntryRepository>(),
            Substitute.For<ISchedulableResourceRepository>(),
            Substitute.For<IAvailabilityProjectionResolver>(),
            Substitute.For<ICapacityBucketAllocator>(),
            Substitute.For<IQuotaCounterService>(),
            _enc,
            Substitute.For<IVenueUnitOfWork>(),
            _l,
            caller,
            NullLogger<CreateHoldCommandHandler>.Instance,
            ScopeGuard(),
            Substitute.For<IFeatureChecker>()
        );

    private ConfirmReservationCommandHandler BuildConfirmHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<IBookingHoldRepository>(),
            Substitute.For<IBookingIdempotencyRecordRepository>(),
            Substitute.For<IBookingStatusHistoryRepository>(),
            Substitute.For<ICapacityLedgerEntryRepository>(),
            Substitute.For<IQuotaCounterService>(),
            _enc,
            Substitute.For<IVenueUnitOfWork>(),
            _l,
            caller,
            Substitute.For<IDateTimeProvider>(),
            NullLogger<ConfirmReservationCommandHandler>.Instance,
            Substitute.For<ISchedulableResourceRepository>(),
            ScopeGuard(),
            Substitute.For<IPriceSnapshotCaptureService>()
        );

    private ConfirmReservationExternalSettlementCommandHandler BuildConfirmExternalSettlementHandler(
        ICurrentUser caller
    ) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<ISchedulableResourceRepository>(),
            Substitute.For<IBookingIdempotencyRecordRepository>(),
            Substitute.For<IVenueUnitOfWork>(),
            _enc,
            new SecureIdMapper(new ScripeSecureIdCodec(_enc)),
            _l,
            caller,
            Substitute.For<IDateTimeProvider>(),
            ScopeGuard(),
            NullLogger<ConfirmReservationExternalSettlementCommandHandler>.Instance
        );

    private CancelReservationCommandHandler BuildCancelHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IReservationRepository>(),
            Substitute.For<IBookingIdempotencyRecordRepository>(),
            Substitute.For<IBookingStatusHistoryRepository>(),
            Substitute.For<ICapacityLedgerEntryRepository>(),
            Substitute.For<IResourceCapacityBucketRepository>(),
            Substitute.For<IBookingHoldRepository>(),
            Substitute.For<IQuotaCounterService>(),
            _enc,
            Substitute.For<IVenueUnitOfWork>(),
            _l,
            caller,
            NullLogger<CancelReservationCommandHandler>.Instance,
            Substitute.For<ISchedulableResourceRepository>(),
            ScopeGuard()
        );
}
