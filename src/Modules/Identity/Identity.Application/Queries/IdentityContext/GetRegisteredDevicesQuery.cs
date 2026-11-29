using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>Get all active registered devices for the calling admin/user.</summary>
public sealed record GetRegisteredDevicesQuery()
    : IQuery<Result<IReadOnlyList<DeviceRegistrationResponse>>>;
