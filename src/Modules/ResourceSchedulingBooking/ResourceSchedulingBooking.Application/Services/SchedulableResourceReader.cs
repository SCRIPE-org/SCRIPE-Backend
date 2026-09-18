using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Services;

/// <summary>
/// RSB adapter for neutral cross-module resource facts. CatalogPricing uses this at quote time;
/// it never receives a repository or a scheduling entity.
/// </summary>
public sealed class SchedulableResourceReader(ISchedulableResourceRepository resources)
    : ISchedulableResourceReader
{
    public async Task<Result<SchedulableResourceSummary>> GetByIdAsync(
        Guid tenantId,
        Guid schedulableResourceId,
        CancellationToken ct = default)
    {
        var resource = await resources.GetByIdAsync(schedulableResourceId, ct);
        if (resource is null || resource.IsDeleted || resource.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, "Schedulable resource not found.");

        return new SchedulableResourceSummary(
            resource.Id,
            tenantId,
            resource.FacilityResourceProfileId,
            resource.PublicationStatus == PublicationStatus.Published &&
            !resource.ArchivedAtUtc.HasValue &&
            !resource.IsComposite);
    }
}
