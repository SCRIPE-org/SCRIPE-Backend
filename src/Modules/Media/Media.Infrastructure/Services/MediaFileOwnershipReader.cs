using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Domain.Entities;

namespace Media.Infrastructure.Services;

/// <summary>
/// Media module's adapter for the cross-module <see cref="IMediaFileOwnershipReader"/> port — the
/// owning-module implementation, wired into DI alongside the rest of the Media module (see
/// <see cref="DependencyInjection.AddMediaModule"/>), the same way
/// <see cref="MediaFileRegistrar"/> is.
/// </summary>
/// <remarks>
/// Reads through <c>IRepository&lt;MediaFile, Guid&gt;</c> rather than the DbSet directly, exactly
/// as <c>MediaEntityExistenceChecker</c> does for the <c>"media.file"</c> key, so both of this
/// port's visibility conditions are enforced by the same machinery every other Media read uses
/// and cannot drift away from it: the repository's <c>GetByIdAsync</c> applies the soft-delete
/// predicate (<c>!e.IsDeleted</c>), and the ambient tenant query filter on <c>MediaDbContext</c>
/// (<c>BaseDbContext.ApplyTenantFilters</c>) applies tenant visibility. Neither is re-implemented
/// here, and no filter-ignoring query (<c>AsNoTrackingIgnoreFilters</c>) is used, because either
/// would silently widen what the caller can see beyond what the module's own reads allow.
///
/// <para>
/// A row the caller cannot see and a row that does not exist therefore both arrive here as a null
/// from the repository and both leave as a null from this method, which is the contract the port's
/// doc comment states and the reason it states it: distinguishing them would disclose the
/// existence of a file the caller has no business knowing about.
/// </para>
///
/// <para>
/// Note that the ambient filter admits tenant-GLOBAL files (<c>MediaFile.TenantId</c> is nullable
/// and the filter is <c>TenantId == null || TenantId == CurrentTenantId</c>), so a non-null return
/// from here is NOT by itself proof that the file belongs to the caller's tenant. That is not a
/// gap in this adapter — it is why the port returns the owner pair and why its consumer fences on
/// that pair rather than on visibility: a tenant-global file carries a null owner pair and so can
/// never match any record.
/// </para>
/// </remarks>
/// <summary>
/// Represents the MediaFileOwnershipReader type.
/// </summary>
public sealed class MediaFileOwnershipReader(IRepository<MediaFile, Guid> mediaFiles)
    : IMediaFileOwnershipReader
{
    /// <inheritdoc />
    public async Task<MediaFileDescriptor?> GetAsync(
        Guid mediaFileId,
        CancellationToken ct = default
    )
    {
        var file = await mediaFiles.GetByIdAsync(mediaFileId, ct);

        return file is null
            ? null
            : new MediaFileDescriptor(
                file.OwnerEntityTypeKey,
                file.OwnerEntityId,
                file.ContentType
            );
    }
}
