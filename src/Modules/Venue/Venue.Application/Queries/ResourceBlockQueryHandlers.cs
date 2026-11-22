using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Resource-scoped reads for the existing blackout and maintenance block truths.</summary>
public sealed class ResourceBlockQueryHandlers
    : IRequestHandler<GetBlackoutsQuery, Result<PagedResult<ResourceBlockListResponse>>>,
        IRequestHandler<GetBlackoutByIdQuery, Result<ResourceBlockResponse>>,
        IRequestHandler<GetMaintenanceBlocksQuery, Result<PagedResult<ResourceBlockListResponse>>>,
        IRequestHandler<GetMaintenanceBlockByIdQuery, Result<ResourceBlockResponse>>
{
    private readonly IBlackoutRepository _blackouts;
    private readonly IMaintenanceBlockRepository _maintenance;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceBlockQueryHandlers"/> class.
    /// </summary>
    public ResourceBlockQueryHandlers(
        IBlackoutRepository blackouts,
        IMaintenanceBlockRepository maintenance,
        ISchedulableResourceRepository resources,
        IIdEncryptionService ids,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope
    )
    {
        _blackouts = blackouts;
        _maintenance = maintenance;
        _resources = resources;
        _ids = ids;
        _l = localizer;
        _scope = scope;
    }

    /// <summary>Handles <see cref="GetBlackoutsQuery"/> with bounded pagination.</summary>
    public async Task<Result<PagedResult<ResourceBlockListResponse>>> Handle(
        GetBlackoutsQuery request,
        CancellationToken ct
    )
    {
        var resource = await AuthorizeResourceAsync(request.ResourceId, ct);
        if (!resource.IsSuccess)
            return resource.Error;
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, total) = await _blackouts.GetPagedAsync(page, pageSize, resource.Value.Id, ct);
        return new PagedResult<ResourceBlockListResponse>(
            items.Select(MapList).ToList(),
            total,
            page,
            pageSize
        );
    }

    /// <summary>Handles <see cref="GetMaintenanceBlocksQuery"/> with bounded pagination.</summary>
    public async Task<Result<PagedResult<ResourceBlockListResponse>>> Handle(
        GetMaintenanceBlocksQuery request,
        CancellationToken ct
    )
    {
        var resource = await AuthorizeResourceAsync(request.ResourceId, ct);
        if (!resource.IsSuccess)
            return resource.Error;
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, total) = await _maintenance.GetPagedAsync(
            page,
            pageSize,
            resource.Value.Id,
            ct
        );
        return new PagedResult<ResourceBlockListResponse>(
            items.Select(MapList).ToList(),
            total,
            page,
            pageSize
        );
    }

    /// <summary>Handles <see cref="GetBlackoutByIdQuery"/>.</summary>
    public async Task<Result<ResourceBlockResponse>> Handle(
        GetBlackoutByIdQuery request,
        CancellationToken ct
    )
    {
        var id = Decrypt(request.Id, "blackout");
        if (!id.IsSuccess)
            return id.Error;
        var entity = await _blackouts.GetSnapshotAsync(id.Value, ct);
        if (entity is null)
            return NotFound("blackout");
        var resource = await AuthorizeResourceByIdAsync(entity.ResourceId, ct);
        return resource.IsSuccess ? MapDetail(entity) : NotFound("blackout");
    }

    /// <summary>Handles <see cref="GetMaintenanceBlockByIdQuery"/>.</summary>
    public async Task<Result<ResourceBlockResponse>> Handle(
        GetMaintenanceBlockByIdQuery request,
        CancellationToken ct
    )
    {
        var id = Decrypt(request.Id, "maintenance");
        if (!id.IsSuccess)
            return id.Error;
        var entity = await _maintenance.GetSnapshotAsync(id.Value, ct);
        if (entity is null)
            return NotFound("maintenance");
        var resource = await AuthorizeResourceByIdAsync(entity.ResourceId, ct);
        return resource.IsSuccess ? MapDetail(entity) : NotFound("maintenance");
    }

    private async Task<Result<Venue.Domain.Entities.SchedulableResource>> AuthorizeResourceAsync(
        string encryptedResourceId,
        CancellationToken ct
    )
    {
        var id = _ids.TryDecrypt(encryptedResourceId);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        return await AuthorizeResourceByIdAsync(id.Value, ct);
    }

    private async Task<
        Result<Venue.Domain.Entities.SchedulableResource>
    > AuthorizeResourceByIdAsync(Guid resourceId, CancellationToken ct)
    {
        var resource = await _resources.GetByIdAsync(resourceId, ct);
        if (resource is null || resource.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        var scope = await _scope.EnsureCanAccessAsync(resource, ct);
        return scope.IsSuccess ? resource : scope.Error;
    }

    private Result<Guid> Decrypt(string id, string kind)
    {
        var decrypted = _ids.TryDecrypt(id);
        return decrypted.HasValue && decrypted != Guid.Empty ? decrypted.Value : NotFound(kind);
    }

    private Error NotFound(string kind) =>
        Error.NotFound(ErrorCodes.NotFound, _l[$"availability.{kind}NotFound"]);

    private ResourceBlockListResponse MapList(Venue.Domain.Entities.Blackout entity) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.ResourceId),
            entity.StartUtc,
            entity.EndUtc,
            entity.TimeZoneId,
            entity.HardBlock,
            entity.Reason,
            entity.CreatedAt,
            entity.Version,
            entity.RowVersion is { Length: > 0 } ? entity.RowVersion : null
        );

    private ResourceBlockListResponse MapList(Venue.Domain.Entities.MaintenanceBlock entity) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.ResourceId),
            entity.StartUtc,
            entity.EndUtc,
            entity.TimeZoneId,
            entity.HardBlock,
            entity.Reason,
            entity.CreatedAt,
            entity.Version,
            entity.RowVersion is { Length: > 0 } ? entity.RowVersion : null
        );

    private ResourceBlockResponse MapDetail(Venue.Domain.Entities.Blackout entity) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.ResourceId),
            entity.StartUtc,
            entity.EndUtc,
            entity.TimeZoneId,
            entity.HardBlock,
            entity.Reason,
            entity.Version,
            entity.CreatedAt,
            entity.ModifiedAt,
            entity.RowVersion is { Length: > 0 } ? entity.RowVersion : null
        );

    private ResourceBlockResponse MapDetail(Venue.Domain.Entities.MaintenanceBlock entity) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.ResourceId),
            entity.StartUtc,
            entity.EndUtc,
            entity.TimeZoneId,
            entity.HardBlock,
            entity.Reason,
            entity.Version,
            entity.CreatedAt,
            entity.ModifiedAt,
            entity.RowVersion is { Length: > 0 } ? entity.RowVersion : null
        );
}
