using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Domain.Entities;
using Media.Domain.Interfaces;

namespace Media.Application.Services;

/// <summary>
/// Fail-closed existence, tenant boundary, and <see cref="IEntityReadAuthorizer"/> owner
/// authorization checker for <c>media.medias</c> and <c>media.file</c>.
/// </summary>
public sealed class MediaEntityExistenceChecker(
    IMediasRepository medias,
    IRepository<MediaFile, Guid> mediaFiles,
    ICurrentUser? currentUser = null,
    IServiceProvider? serviceProvider = null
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
        if (
            currentUser is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        return entityTypeKey.Trim().ToLowerInvariant() switch
        {
            "media.medias" => await ExistsMediasAsync(entityId, tenantId, ct),
            "media.file" => await ExistsMediaFileAsync(entityId, tenantId, ct),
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
        if (currentUser is null || string.IsNullOrWhiteSpace(entityTypeKey) || entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var normalized = entityTypeKey.Trim().ToLowerInvariant();
        if (normalized == "media.medias")
        {
            var rows = await medias.FindAsync(e => entityIds.Contains(e.Id) && !e.IsDeleted, ct);
            return rows.Where(e =>
                    MediasAccessGuard.CanAccessTenant(currentUser, e.TenantId, tenantId)
                )
                .Select(e => e.Id)
                .ToHashSet();
        }

        if (normalized == "media.file")
        {
            var files = await mediaFiles.FindAsync(
                e => entityIds.Contains(e.Id) && !e.IsDeleted,
                ct
            );
            var allowed = new HashSet<Guid>();
            foreach (var file in files)
            {
                if (await CanAccessMediaFileAsync(file, tenantId, ct))
                    allowed.Add(file.Id);
            }

            return allowed;
        }

        return new HashSet<Guid>();
    }

    private async Task<bool> ExistsMediasAsync(
        Guid id,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var row = await medias.GetByIdAsync(id, ct);
        return row is not null
            && !row.IsDeleted
            && MediasAccessGuard.CanAccessTenant(currentUser, row.TenantId, requestedTenantId);
    }

    private async Task<bool> ExistsMediaFileAsync(
        Guid id,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var file = await mediaFiles.GetByIdAsync(id, ct);
        return file is not null
            && !file.IsDeleted
            && await CanAccessMediaFileAsync(file, requestedTenantId, ct);
    }

    private async Task<bool> CanAccessMediaFileAsync(
        MediaFile file,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var hasType = !string.IsNullOrWhiteSpace(file.OwnerEntityTypeKey);
        var hasId = file.OwnerEntityId is { } oid && oid != Guid.Empty;

        // Half-populated owner pairs never fall back to ownerless access.
        if (hasType != hasId)
            return false;

        if (!hasType)
        {
            if (file.TenantId is null)
            {
                return requestedTenantId is null || requestedTenantId == Guid.Empty;
            }

            return MediasAccessGuard.CanAccessTenant(currentUser, file.TenantId, requestedTenantId);
        }

        if (
            file.TenantId is null
            || file.TenantId == Guid.Empty
            || !MediasAccessGuard.CanAccessTenant(currentUser, file.TenantId, requestedTenantId)
        )
        {
            return false;
        }

        if (file.OwnerEntityTypeKey!.Equals("media.file", StringComparison.OrdinalIgnoreCase))
            return false;

        var authorizer =
            serviceProvider?.GetService(typeof(IEntityReadAuthorizer)) as IEntityReadAuthorizer;
        return authorizer is not null
            && await authorizer.CanReadAsync(
                file.OwnerEntityTypeKey!,
                file.OwnerEntityId!.Value,
                ct
            );
    }
}
