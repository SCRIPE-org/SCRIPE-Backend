using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.PlatformHealth;

namespace Identity.Application.Queries.PlatformHealth;

/// <summary>
/// Query for retrieving the real-time health and observability vitals of the platform.
/// Strictly accessible to global platform superadmins with observability.view permission.
/// </summary>
public sealed record GetPlatformHealthQuery : IRequest<Result<PlatformHealthResponse>>;
