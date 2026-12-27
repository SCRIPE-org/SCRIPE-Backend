using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>
/// Represents the GetRegisteredDevicesQueryHandler type.
/// </summary>
public sealed class GetRegisteredDevicesQueryHandler
    : IRequestHandler<GetRegisteredDevicesQuery, Result<IReadOnlyList<DeviceRegistrationResponse>>>
{
    private readonly IDeviceRegistrationRepository _devices;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetRegisteredDevicesQueryHandler"/>.
    /// </summary>
    /// <param name="devices">Repository for querying registered principal devices.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public GetRegisteredDevicesQueryHandler(
        IDeviceRegistrationRepository devices,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _devices = devices;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles <see cref="GetRegisteredDevicesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<DeviceRegistrationResponse>>> Handle(
        GetRegisteredDevicesQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var items = _currentUser.IsOperationalUser
            ? await _devices.GetActiveForUserAsync(_currentUser.Id.Value, ct)
            : await _devices.GetActiveForCustomerAccountAsync(_currentUser.Id.Value, ct);

        return items
            .Select(d => new DeviceRegistrationResponse(
                _idEncryption.Encrypt(d.Id),
                d.DeviceIdentifier,
                d.DeviceName,
                d.Platform,
                d.RegisteredAt,
                d.LastSeenAt,
                d.IsRevoked
            ))
            .ToList();
    }
}
