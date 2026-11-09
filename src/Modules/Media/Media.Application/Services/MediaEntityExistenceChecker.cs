using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Domain.Entities;
using Media.Domain.Interfaces;

namespace Media.Application.Services;

/// <summary>
/// Tenant scoping is handled by each repository's underlying DbContext (automatic EF query
/// filter on the entity's own TenantId column, same as every other read in this module) --
/// the explicit tenantId parameter is accepted for interface consistency but the ambient
/// filter already does the real enforcement. This also correctly resolves existence for a
/// no-tenant/system caller: both Medias and MediaFile have a nullable TenantId where null
/// means a genuine system-level/tenant-global record (see each entity's own doc comment --
/// a narrow exception, not a general "public" escape hatch), and the ambient filter's
/// "TenantId is null OR TenantId == CurrentTenantId" disjunct (BaseDbContext.ApplyTenantFilters)
/// already surfaces those global rows to every tenant, and exclusively those rows to a caller
/// with no tenant context -- same pattern as PartyKernelEntityExistenceChecker/
/// ComplianceEntityExistenceChecker.
///
/// MediaFile has no dedicated repository interface -- it is created via IMediaFileRegistrar
/// (the chunked-upload/registrar flow), not a conventional CreateMediaFileCommand -- so the
/// generic IRepository&lt;MediaFile, Guid&gt; is injected directly here, same as
/// IntegrationsEntityExistenceChecker does for ApiKey.
/// </summary>
public sealed class MediaEntityExistenceChecker(
    IMediasRepository medias,
    IRepository<MediaFile, Guid> mediaFiles
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["media.medias", "media.file"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "media.medias" => await medias.GetByIdAsync(entityId, ct) is not null,
            "media.file" => await mediaFiles.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "media.medias" => (await medias.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "media.file" => (await mediaFiles.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
