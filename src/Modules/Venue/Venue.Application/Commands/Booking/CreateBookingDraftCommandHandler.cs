using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for CreateBookingDraftCommand (T01). Validates the resource and every distinct contact
/// id fail-closed (D-25) before writing anything, then creates the single Reservation row that
/// carries the booking through its entire lifecycle (Decision Register, 2026-08-07 changelog).
/// </summary>
public sealed partial class CreateBookingDraftCommandHandler
    : IRequestHandler<CreateBookingDraftCommand, Result<string>>
{
    /// <summary>Only the actions this work package's 3 commands actually use are seeded (ResourceSchedulingBookingPermissionProvider) — see that provider for the naming-convention rationale (D-02 2026-08-07 changelog entry).</summary>
    private const string CreatePermission = "reservations.create";
    private const string IdempotencyOperationName = "ResourceSchedulingBooking.CreateBookingDraft";

    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly IContactReader _contactReader;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IFeatureChecker _featureChecker;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateBookingDraftCommandHandler"/> class.
    /// </summary>
    /// <param name="reservationRepository">Repository for reservation aggregates.</param>
    /// <param name="resourceRepository">Repository for schedulable resources.</param>
    /// <param name="historyRepository">Repository for booking status transition history.</param>
    /// <param name="contactReader">Cross-module contact validation reader.</param>
    /// <param name="idEncryption">Identifier encryption service.</param>
    /// <param name="unitOfWork">Venue module unit of work.</param>
    /// <param name="localizer">Shared localization service.</param>
    /// <param name="currentUser">Authenticated current user context.</param>
    /// <param name="scope">Operational scope authorization guard.</param>
    /// <param name="featureChecker">Tenant feature and quota limit checker.</param>
    /// <param name="idempotencyRepository">Repository for durable booking idempotency receipts.</param>
    /// <param name="slotPolicyValidator">Optional resource slot policy validator.</param>
    public CreateBookingDraftCommandHandler(
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IBookingStatusHistoryRepository historyRepository,
        IContactReader contactReader,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        VenueOperationalScopeGuard scope,
        IFeatureChecker featureChecker,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
    )
    {
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _historyRepository = historyRepository;
        _contactReader = contactReader;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _featureChecker = featureChecker;
        _idempotencyRepository = idempotencyRepository;
        _slotPolicyValidator = slotPolicyValidator;
    }

    /// <summary>
    /// Executes draft reservation validation, idempotent replay checks, and initial Draft persistence.
    /// </summary>
    /// <param name="request">Draft booking command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Encrypted reservation identifier on success or replay; otherwise an error result.</returns>
    public async Task<Result<string>> Handle(
        CreateBookingDraftCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // D-21: authorization is re-resolved from trusted server context at execution, before
        // commit — never from a client-supplied claim or a permission set cached at page load.
        if (!_currentUser.HasPermission(CreatePermission))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        if (request.IdempotencyKey is not null)
        {
            var keyResult = IdempotencyKey.Create(
                tenantId.Value,
                IdempotencyOperationName,
                request.IdempotencyKey
            );
            if (!keyResult.IsSuccess)
            {
                return Result.Failure<string>(keyResult.Error);
            }
        }

        var resourceId = _idEncryption.TryDecrypt(request.ResourceId);
        if (!resourceId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        }

        var resource = await _resourceRepository.GetByIdAsync(resourceId.Value, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        if (
            resource.ArchivedAtUtc.HasValue
            || resource.PublicationStatus != PublicationStatus.Published
        )
        {
            return Error.Validation(
                "resource.notPublished",
                _l[
                    "booking.resourceNotPublished",
                    "This resource or space is not ready for bookings. Please complete setup first."
                ]
            );
        }

        if (request.Quantity < 1)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.quantityInvalid"]);
        }

        var startUtc = DateTime.SpecifyKind(request.RequestedStartUtc, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.RequestedEndUtc, DateTimeKind.Utc);
        if (endUtc <= startUtc)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.intervalInvalid"]);
        }

        var customerResult = await ResolveContactAsync(tenantId.Value, request.CustomerContactId, ct);
        if (!customerResult.IsSuccess)
        {
            return customerResult.Error;
        }

        var bookerResult = string.IsNullOrWhiteSpace(request.BookerContactId)
            ? Result.Success(customerResult.Value)
            : await ResolveContactAsync(tenantId.Value, request.BookerContactId, ct);
        if (!bookerResult.IsSuccess)
        {
            return bookerResult.Error;
        }

        var payerResult = string.IsNullOrWhiteSpace(request.PayerContactId)
            ? Result.Success(customerResult.Value)
            : await ResolveContactAsync(tenantId.Value, request.PayerContactId, ct);
        if (!payerResult.IsSuccess)
        {
            return payerResult.Error;
        }

        var requestFingerprint = CreateRequestFingerprint(
            resourceId.Value,
            customerResult.Value,
            bookerResult.Value,
            payerResult.Value,
            startUtc,
            endUtc,
            request.Quantity
        );

        if (request.IdempotencyKey is not null)
        {
            var existing = await _idempotencyRepository.GetAsync(
                IdempotencyOperationName,
                request.IdempotencyKey,
                ct
            );
            if (existing is not null)
            {
                return ReplayDraft(existing, requestFingerprint);
            }
        }

        var policyResult = await ValidateSlotAndAdvancePolicyAsync(
            tenantId.Value,
            resource,
            startUtc,
            endUtc,
            ct
        );
        if (!policyResult.IsSuccess)
        {
            return policyResult.Error;
        }

        return await CommitDraftWithOptionalIdempotencyAsync(
            tenantId.Value,
            resourceId.Value,
            customerResult.Value,
            bookerResult.Value,
            payerResult.Value,
            startUtc,
            endUtc,
            request.Quantity,
            request.IdempotencyKey,
            requestFingerprint,
            ct
        );
    }
}
