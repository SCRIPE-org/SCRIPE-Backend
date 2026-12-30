using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Generates a guest access link and dispatches it via email without failing the underlying reservation workflow if delivery fails.
/// </summary>
public sealed class SendGuestLinkCommandHandler
    : IRequestHandler<SendGuestLinkCommand, Result<SendGuestLinkResponse>>
{
    private readonly ISender _mediator;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly VenueOperationalScopeGuard _scopeGuard;
    private readonly IContactReader _contactReader;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<SendGuestLinkCommandHandler> _logger;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendGuestLinkCommandHandler"/> class.
    /// </summary>
    public SendGuestLinkCommandHandler(
        ISender mediator,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scopeGuard,
        IContactReader contactReader,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<SendGuestLinkCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _mediator = mediator;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _scopeGuard = scopeGuard;
        _contactReader = contactReader;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
        _l = localizer;
    }

    /// <summary>
    /// Generates an updated guest access link and emails it to the specified recipient.
    /// </summary>
    /// <param name="request">Command specifying the reservation and recipient email address.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Delivery outcome indicating whether the email was sent.</returns>
    public async Task<Result<SendGuestLinkResponse>> Handle(
        SendGuestLinkCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["auth.tenantContextRequired"]
            );
        }

        var reservationId = _idEncryption.TryDecrypt(request.EncryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || resource.TenantId != tenantId.Value
            || !(await _scopeGuard.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        // Generate guest link
        var linkResult = await _mediator.Send(
            new GenerateGuestAccessCommand(request.EncryptedReservationId),
            ct
        );
        if (!linkResult.IsSuccess)
        {
            return Result.Failure<SendGuestLinkResponse>(linkResult.Error);
        }

        var recipientEmail = request.RecipientEmail?.Trim();
        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            return Error.Validation(ErrorCodes.Required, _l["guest.recipientEmailRequired"]);
        }

        var subject = $"Your Reservation Details - {reservation.ReservationNumber}";
        var body =
            $@"Hello,

Here is your secure link to view your reservation {reservation.ReservationNumber}:

{linkResult.Value.GuestAccessLink}

You can view details, schedule instructions, and manage your reservation directly without creating an account.
This link will remain active through {linkResult.Value.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC.

Thank you!";

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Ops)
                .SendEmailAsync(recipientEmail, subject, body, ct);

            _logger.LogInformation(
                "Guest reservation link sent to recipient for ReservationId {ReservationId}.",
                reservation.Id
            );

            return Result.Success(new SendGuestLinkResponse(Sent: true, Recipient: recipientEmail));
        }
        catch (Exception ex)
        {
            // Non-fatal communication failure: must not rollback or fail reservation state (Section 10 & Correction 1)
            _logger.LogWarning(
                ex,
                "Failed to send guest link email for ReservationId {ReservationId}.",
                reservation.Id
            );
            return Result.Success(
                new SendGuestLinkResponse(Sent: false, Recipient: recipientEmail)
            );
        }
    }
}
