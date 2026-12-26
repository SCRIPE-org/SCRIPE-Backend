using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the RevokeDeviceCommandHandler type.
/// </summary>
public sealed class RevokeDeviceCommandHandler : IRequestHandler<RevokeDeviceCommand, Result>
{
    private readonly IDeviceRegistrationRepository _devices;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeDeviceCommandHandler"/> class.
    /// </summary>
    public RevokeDeviceCommandHandler(
        IDeviceRegistrationRepository devices,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IPublisher publisher,
        ILocalizer l
    )
    {
        _devices = devices;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _publisher = publisher;
        _l = l;
    }

    /// <summary>
    /// Handles the revoke device operation.
    /// </summary>
    public async Task<Result> Handle(RevokeDeviceCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var deviceIdDecrypted = _idEncryption.TryDecrypt(request.DeviceRegistrationId);
        if (deviceIdDecrypted is null || deviceIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("device") }]
            );
        }
        var deviceId = deviceIdDecrypted.Value;

        var device = await _devices.GetByIdAsync(deviceId, ct);
        if (device is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["identityContext.deviceNotFound"]);
        }

        // Owner check: an user or customer account may only revoke their own device unless they are a
        // system protected admin managing devices on another admin's behalf.
        var isOwner =
            (device.UserId.HasValue && device.UserId == _currentUser.Id)
            || (device.CustomerAccountId.HasValue && device.CustomerAccountId == _currentUser.Id);
        if (!isOwner && !_currentUser.IsSystemProtectedAdmin)
        {
            return Error.Forbidden();
        }

        device.IsRevoked = true;
        device.RevokedAt = DateTime.UtcNow;
        _devices.Update(device);
        await _unitOfWork.SaveChangesAsync(ct);

        await _publisher.Publish(
            new DomainEventNotification<DeviceRevokedEvent>(
                new DeviceRevokedEvent(device.Id, device.UserId, device.CustomerAccountId)
            ),
            ct
        );

        return Result.Success();
    }
}
