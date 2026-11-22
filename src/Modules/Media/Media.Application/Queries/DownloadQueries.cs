using System;
using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Media.Application.Queries;

/// <summary>
/// Query to retrieve download information for a file.
/// </summary>
public record GetDownloadInfoQuery(string FilePath) : IQuery<DownloadInfo?>;

/// <summary>
/// Query to retrieve a file stream for a specific byte range.
/// </summary>
public record GetFileStreamQuery(string FilePath, long? RangeStart, long? RangeEnd)
    : IQuery<Stream?>;

/// <summary>
/// Command to create a temporary download session.
/// </summary>
public record CreateDownloadSessionCommand(string FilePath, TimeSpan Expiration)
    : ICommand<string>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Query to validate a temporary download session and retrieve the corresponding file path.
/// </summary>
public record ValidateSessionQuery(string SessionId) : IQuery<string?>;

/// <summary>
/// Asks whether the current caller is allowed to read the file at
/// <paramref name="FilePath"/>.
/// </summary>
/// <remarks>
/// Files are stored flat as <c>{guid}.{ext}</c> with no per-tenant folder, so
/// the storage layout encodes no boundary and an unguessable name was the only
/// thing protecting a download. This resolves the path back to its
/// <c>MediaFile</c> row through the tenant-filtered DbContext: if the row
/// belongs to another tenant the global query filter hides it and the answer is
/// false, which the controller surfaces as 404.
///
/// A <c>MediaFile</c> row with a null <c>TenantId</c> is the one deliberate
/// exception: <c>BaseDbContext</c>'s tenant filter treats null as visible to
/// every caller, including a fully anonymous one. This is used on purpose for
/// tenant branding logos/favicons (already public by design on the
/// unauthenticated login page) and system-wide default branding assets — see
/// <c>IMediaFileRegistrar</c>. Every other file keeps a concrete owning
/// <c>TenantId</c> and stays tenant-isolated as described above.
///
/// <para>
/// P-2: when a row carries an owning record (<c>MediaFile.OwnerEntityTypeKey</c> and
/// <c>OwnerEntityId</c>), the tenant filter is no longer sufficient. Being able to view SOME media in
/// a tenant must not mean being able to fetch a document attached to a record the caller cannot open
/// -- for a youth sports product that document is about a minor. So an owned file additionally
/// requires authorization for its owning record, delegated to <c>IEntityReadAuthorizer</c> rather
/// than decided here: Media has no business knowing what guards a staff member.
/// </para>
///
/// <para>
/// DENY BY DEFAULT. An owner naming an entity type that no module in this deployment can resolve is
/// refused, not waved through. Otherwise recording an owner would make a file LESS safe than leaving
/// it ownerless, which would be a perverse outcome for a column added to tighten access.
/// </para>
/// </remarks>
/// <summary>
/// Represents the CanAccessFileQuery type.
/// </summary>
public record CanAccessFileQuery(string FilePath) : IQuery<bool>;

/// <summary>
/// Handler for download queries and commands.
/// </summary>
public sealed class DownloadQueryHandler
    : IRequestHandler<GetDownloadInfoQuery, DownloadInfo?>,
        IRequestHandler<GetFileStreamQuery, Stream?>,
        IRequestHandler<CreateDownloadSessionCommand, Result<string>>,
        IRequestHandler<ValidateSessionQuery, string?>,
        IRequestHandler<CanAccessFileQuery, bool>
{
    private readonly IDownloadService _downloadService;
    private readonly IRepository<MediaFile, Guid> _mediaFiles;
    private readonly IEntityReadAuthorizer _ownerAuthorizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadQueryHandler"/> class.
    /// </summary>
    public DownloadQueryHandler(
        IDownloadService downloadService,
        IRepository<MediaFile, Guid> mediaFiles,
        IEntityReadAuthorizer ownerAuthorizer
    )
    {
        _downloadService = downloadService;
        _mediaFiles = mediaFiles;
        _ownerAuthorizer = ownerAuthorizer;
    }

    /// <inheritdoc />
    public async Task<bool> Handle(CanAccessFileQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FilePath))
            return false;

        // Normalise separators so a Windows-style path and a URL-style path
        // resolve to the same stored value. MediaFilePathNormalizer is the
        // single source of truth for this shape — anything that writes
        // StoragePath/PublicUrl (e.g. IMediaFileRegistrar) must use the exact
        // same transform, since only this side of the comparison is normalized.
        var needle = MediaFilePathNormalizer.Normalize(request.FilePath);

        // FindAsync, not AnyAsync: the owner columns are needed to finish the decision, so the rows
        // themselves have to come back. It reads through the same tenant-filtered DbSet and applies
        // the same soft-delete guard the previous AnyAsync did — Repository.FindAsync is
        // DbSet.Where(!IsDeleted).Where(predicate) — so the tenant filter remains the first half of
        // the authorization check, exactly as before.
        //
        // A path can in principle match more than one row (StoragePath on one, PublicUrl on another),
        // so every candidate is considered and access is granted if ANY of them is reachable. Taking
        // only the first match would deny a caller who legitimately owns the second.
        var candidates = await _mediaFiles.FindAsync(
            f => f.StoragePath == needle || f.PublicUrl == needle,
            ct
        );

        if (candidates.Count == 0)
        {
            return false;
        }

        foreach (var candidate in candidates)
        {
            var hasType = !string.IsNullOrWhiteSpace(candidate.OwnerEntityTypeKey);
            var hasId =
                candidate.OwnerEntityId is not null && candidate.OwnerEntityId != Guid.Empty;

            // No owner recorded at all: library-style media (folder assets, tenant branding).
            // Behaves exactly as it did before P-2 — the tenant filter above is the whole check.
            if (!hasType && !hasId)
            {
                return true;
            }

            // Exactly one half recorded. This is DENIED rather than treated as ownerless, which is
            // the opposite of the obvious reading. The row plainly intends to be owned, so falling
            // back to "no owner, allow" would let a half-written or tampered row skip the very check
            // it was meant to be subject to — and there is no id to authorize against, so there is no
            // safe way to allow it. MediaFileOwner makes this unreachable through the registration
            // API; this covers a direct database write or a future bug on some other path.
            if (!hasType || !hasId)
            {
                continue;
            }

            // Owned: the caller must be able to read the owning record. IEntityReadAuthorizer denies
            // for an unregistered entity type and for one no module in this deployment can resolve,
            // so a half-configured host fails closed.
            if (
                await _ownerAuthorizer.CanReadAsync(
                    candidate.OwnerEntityTypeKey!,
                    candidate.OwnerEntityId!.Value,
                    ct
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Handles the request to retrieve download information.
    /// </summary>
    public async Task<DownloadInfo?> Handle(GetDownloadInfoQuery request, CancellationToken ct)
    {
        return await _downloadService.GetDownloadInfoAsync(request.FilePath, ct);
    }

    /// <summary>
    /// Handles the request to retrieve a file stream.
    /// </summary>
    public async Task<Stream?> Handle(GetFileStreamQuery request, CancellationToken ct)
    {
        return await _downloadService.GetFileStreamAsync(
            request.FilePath,
            request.RangeStart,
            request.RangeEnd,
            ct
        );
    }

    /// <summary>
    /// Handles the command to create a download session.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateDownloadSessionCommand request,
        CancellationToken ct
    )
    {
        var sessionId = await _downloadService.CreateDownloadSessionAsync(
            request.FilePath,
            request.Expiration,
            ct
        );
        return Result<string>.Success(sessionId);
    }

    /// <summary>
    /// Handles the query to validate a session.
    /// </summary>
    public async Task<string?> Handle(ValidateSessionQuery request, CancellationToken ct)
    {
        return await _downloadService.ValidateSessionAsync(request.SessionId, ct);
    }
}
