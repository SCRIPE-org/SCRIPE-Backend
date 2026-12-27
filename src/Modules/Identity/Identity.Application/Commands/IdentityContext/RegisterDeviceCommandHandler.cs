using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the RegisterDeviceCommandHandler type.
/// </summary>
public sealed class RegisterDeviceCommandHandler
    : IRequestHandler<RegisterDeviceCommand, Result<string>>
{
    private readonly IDeviceRegistrationRepository _devices;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterDeviceCommandHandler"/> class.
    /// </summary>
    public RegisterDeviceCommandHandler(
        IDeviceRegistrationRepository devices,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _devices = devices;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles the register device operation.
    /// </summary>
    public async Task<Result<string>> Handle(RegisterDeviceCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var callerTenantId = _currentUser.ClaimTenantId
            ?? (_currentUser.ContextTenantId.HasValue ? null : _currentUser.TenantId);

        var existing = await _devices.GetByDeviceIdentifierAsync(
            request.DeviceIdentifier,
            callerTenantId,
            ct
        );
        if (existing is not null)
        {
            var isOwner = _currentUser.IsOperationalUser
                ? existing.UserId == _currentUser.Id && existing.CustomerAccountId is null
                : existing.CustomerAccountId == _currentUser.Id && existing.UserId is null;
            if (!isOwner)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Device identifier is already registered to another account."
                );
            }

            existing.DeviceName = request.DeviceName;
            existing.Platform = request.Platform;
            existing.PushToken = request.PushToken;
            existing.LastSeenAt = DateTime.UtcNow;
            existing.IsRevoked = false;
            existing.RevokedAt = null;
            _devices.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
            return _idEncryption.Encrypt(existing.Id);
        }

        var device = new DeviceRegistration
        {
            UserId = _currentUser.IsOperationalUser ? _currentUser.Id : null,
            CustomerAccountId = _currentUser.IsOperationalUser ? null : _currentUser.Id,
            TenantId = callerTenantId,
            DeviceIdentifier = request.DeviceIdentifier,
            DeviceName = request.DeviceName,
            Platform = request.Platform,
            PushToken = request.PushToken,
            RegisteredAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
        };

        await _devices.AddAsync(device, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(device.Id);
    }
}
