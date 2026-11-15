using Core.Application.Abstractions;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Shared application policy for the blackout and maintenance-block aggregates.
/// Coordinates tenant scoping, timezone conversion, and optimistic concurrency.
/// </summary>
public sealed partial class ResourceBlockAuthoringService
{
    private readonly ISchedulableResourceRepository _resources;
    private readonly IBlackoutRepository _blackouts;
    private readonly IMaintenanceBlockRepository _maintenance;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly ILogger<ResourceBlockAuthoringService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceBlockAuthoringService"/> class.
    /// </summary>
    public ResourceBlockAuthoringService(
        ISchedulableResourceRepository resources,
        IBlackoutRepository blackouts,
        IMaintenanceBlockRepository maintenance,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        VenueOperationalScopeGuard scope,
        ILogger<ResourceBlockAuthoringService> logger
    )
    {
        _resources = resources;
        _blackouts = blackouts;
        _maintenance = maintenance;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _logger = logger;
    }
}
