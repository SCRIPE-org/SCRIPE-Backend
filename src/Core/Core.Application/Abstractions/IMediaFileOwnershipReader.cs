namespace Core.Application.Abstractions;

/// <summary>
/// The two facts a consumer needs about a media file in order to decide whether a record may
/// point at it: who owns it, and what it is. Never Media's own <c>MediaFile</c> entity â€” no EF
/// navigation or repository crosses this boundary.
/// </summary>
/// <param name="OwnerEntityTypeKey">
/// Registered entity-type key of the record this file is attached to, or <see langword="null"/>
/// for library-style media â€” folder assets, tenant branding â€” which has no owning record. Always
/// read together with <paramref name="OwnerEntityId"/>: a half-populated owner is not
/// representable at the registration boundary (see <see cref="MediaFileOwner"/>), so a consumer
/// that finds one half null must treat the file as unowned.
/// </param>
/// <param name="OwnerEntityId">Id of the owning record. See <paramref name="OwnerEntityTypeKey"/>.</param>
/// <param name="ContentType">
/// Stored MIME content type, for consumers that must additionally constrain WHAT kind of file may
/// be referenced (an image-only field cannot accept a PDF). Reported as stored; it is the value
/// recorded at registration, not a re-sniff of the bytes.
/// </param>
/// <remarks>
/// THERE IS DELIBERATELY NO TenantId ON THIS RECORD, and adding one would be a regression. Two
/// reasons. First, the fence a consumer is meant to apply is the OWNER PAIR, not the tenant id:
/// <c>MediaFile.TenantId</c> is nullable and <c>BaseDbContext.ApplyTenantFilters</c> builds
/// <c>TenantId == null || TenantId == CurrentTenantId</c>, so a null tenant id means
/// tenant-global â€” a row the ambient filter already exposes to every tenant, including anonymous
/// callers. Handing a consumer that value would invite a second check that looks equivalent to the
/// owner-pair check and is strictly weaker than it. Second, a port should expose what its consumer
/// needs to decide, not the shape of the row behind it.
/// </remarks>
/// <summary>
/// Represents the MediaFileDescriptor type.
/// </summary>
public sealed record MediaFileDescriptor(
    string? OwnerEntityTypeKey,
    Guid? OwnerEntityId,
    string ContentType);

/// <summary>
/// Cross-module read access to the ownership of a single Media file, for consumers that must
/// verify a media reference belongs to the record being edited before accepting it.
/// </summary>
/// <remarks>
/// Non-Media modules must not depend on Media's <c>MediaFile</c> entity or repository directly â€”
/// every module's Application project only references its own Domain project plus
/// <c>Core.Application</c>, never another module's Application project. This neutral port keeps
/// that boundary intact: it is implemented by the Media module (see <c>Media.Infrastructure</c>)
/// and wired into the shared DI container, the same shape already used for
/// <see cref="IMediaFileRegistrar"/> (port here, adapter in the owning module).
/// </remarks>
/// <summary>
/// Represents the IMediaFileOwnershipReader type.
/// </summary>
public interface IMediaFileOwnershipReader
{
    /// <summary>
    /// Returns the file's ownership facts, or <see langword="null"/>.
    ///
    /// <para>
    /// A NULL RETURN MEANS "NOT FOUND **OR** NOT VISIBLE TO THIS CALLER", and the two are
    /// deliberately indistinguishable. That indistinguishability is the point, not an
    /// implementation shortcut: telling a caller that a file exists but is not theirs discloses
    /// its existence, which is exactly the enumeration oracle a probe of guessed ids wants. Same
    /// posture as <see cref="IFacilityResourceProfileReader"/>, where a foreign and a non-existent
    /// id return the identical outcome.
    /// </para>
    ///
    /// <para>
    /// A CONSUMER MUST THEREFORE FAIL CLOSED ON NULL â€” refuse the reference, with a message that
    /// says no more than "not found". Do not retry with a wider query, do not fall back to a
    /// filter-ignoring read, and do not report the distinction upward even if a future
    /// implementation could make it.
    /// </para>
    /// </summary>
    Task<MediaFileDescriptor?> GetAsync(Guid mediaFileId, CancellationToken ct = default);
}
