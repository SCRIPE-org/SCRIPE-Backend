using System.Globalization;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using global::Media.Application.Abstractions;
using global::Media.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// File download endpoints with resumable download support.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Media")]
[Authorize]
[EnableRateLimiting("per-user")]
public class DownloadsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<DownloadsController> _logger;

    /// <summary>
    /// Path segments identifying "low-trust" media classes -- a caller's own
    /// avatar and the tenant's own branding/logo/favicon -- that any
    /// authenticated user may view regardless of role, matching
    /// <see cref="Core.Infrastructure.Services.FileService"/>'s
    /// "profile-image"/"admin-image"/"tenant-logo" scheme RequestPaths. This is
    /// deliberately narrower than the full <c>medias.view</c> permission, which
    /// still gates every other scheme (documents, videos, generic uploads, etc.)
    /// exactly as before.
    /// </summary>
    private static readonly string[] LowTrustMediaPathSegments =
    [
        "api/files/profile-images/",
        "api/files/admin-images/",
        "api/files/tenant-logos/",
    ];

    public DownloadsController(
        ISender mediator,
        ICurrentUser currentUser,
        ILogger<DownloadsController> logger
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>
    /// Download a file by path.
    /// </summary>
    /// <remarks>
    /// Requires <c>medias.view</c> -- unless <paramref name="filePath"/> is a
    /// low-trust avatar/branding asset, in which case any authenticated caller
    /// may view it (see <see cref="CanBypassMediaViewPermission"/>) -- and,
    /// separately, that the file belongs to the caller's tenant. Authentication
    /// alone used to be enough here, which made this endpoint a way around the
    /// properly-gated MediasController: uploads are stored flat as
    /// <c>{guid}.{ext}</c>, so possession of a path — from a shared link, a log,
    /// or a forwarded URL — was full authorization.
    /// A file outside the caller's tenant returns 404, not 403, so the response
    /// does not confirm that the path exists.
    /// </remarks>
    [HttpGet("{*filePath}")]
    public async Task<IActionResult> Download(string filePath, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return BadRequest("File path is required");
        }

        if (!CanBypassMediaViewPermission(filePath))
        {
            return Forbid();
        }

        if (!await _mediator.Send(new CanAccessFileQuery(filePath), ct))
        {
            _logger.LogWarning(
                "Denied download of '{FilePath}' — not visible to the caller's tenant",
                filePath
            );
            return NotFound();
        }

        DownloadInfo? info;
        try
        {
            info = await _mediator.Send(new GetDownloadInfoQuery(filePath));
        }
        catch (Exception ex)
        {
            // GetFullPath (Core.Infrastructure.Services.DownloadService) rejects a
            // handful of malformed path shapes (embedded colon, leading \\ or //)
            // by throwing SecurityException, which is not in
            // DomainExceptionHandler's allowlist and would otherwise propagate to
            // the global exception middleware as an unhandled 500. In practice
            // CanAccessFileQuery above already means this path matched a real,
            // accessible MediaFile row, so this is defense-in-depth, not the
            // primary guard -- but a clean NotFound is still the correct response
            // to any unexpected filesystem-resolution failure here, not a crash.
            _logger.LogWarning(ex, "Failed to resolve download info for '{FilePath}'", filePath);
            return NotFound();
        }

        if (info is null)
        {
            return NotFound();
        }

        // Check If-None-Match header for caching
        if (Request.Headers.TryGetValue("If-None-Match", out var etag) && etag == info.ETag)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        // Handle Range requests for resumable downloads
        var (rangeStart, rangeEnd, isInvalidRange) = ParseRangeHeader(info.FileSize);
        if (isInvalidRange)
        {
            Response.Headers.AcceptRanges = "bytes";
            Response.Headers.ContentRange = $"bytes */{info.FileSize}";
            return StatusCode(StatusCodes.Status416RangeNotSatisfiable);
        }

        Stream? stream;
        try
        {
            stream = await _mediator.Send(new GetFileStreamQuery(filePath, rangeStart, rangeEnd));
        }
        catch (Exception ex)
        {
            // Same filesystem-resolution call as GetDownloadInfoQuery above, on the
            // exact same path -- see the comment there. Kept as its own try/catch
            // rather than assuming the first call's success guarantees this one
            // can't throw.
            _logger.LogWarning(ex, "Failed to resolve file stream for '{FilePath}'", filePath);
            return NotFound();
        }

        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers.ETag = info.ETag;
        Response.Headers.AcceptRanges = "bytes";
        Response.Headers.LastModified = info.LastModified.ToString("R");

        if (rangeStart.HasValue)
        {
            var start = rangeStart.Value;
            var end = rangeEnd ?? (info.FileSize - 1);
            var length = end - start + 1;

            Response.Headers.ContentRange = $"bytes {start}-{end}/{info.FileSize}";
            Response.StatusCode = StatusCodes.Status206PartialContent;

            return File(stream, info.ContentType, info.FileName, enableRangeProcessing: true);
        }

        return File(stream, info.ContentType, info.FileName, enableRangeProcessing: true);
    }

    /// <summary>
    /// Create a temporary download session for secure downloads.
    /// </summary>
    /// <remarks>
    /// Requires <c>medias.view</c> unless <paramref name="request"/>'s path is a
    /// low-trust avatar/branding asset (see <see cref="CanBypassMediaViewPermission"/>),
    /// matching <see cref="Download"/> exactly.
    /// </remarks>
    [HttpPost("session")]
    public async Task<IActionResult> CreateSession(
        [FromBody] CreateDownloadSessionRequest request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(request.FilePath))
        {
            return BadRequest("File path is required");
        }

        if (!CanBypassMediaViewPermission(request.FilePath))
        {
            return Forbid();
        }

        // Access MUST be checked before anything that touches the filesystem
        // (GetDownloadInfoQuery below, wrapped in its own try/catch as
        // defense-in-depth). A file that doesn't exist and a file the caller's
        // tenant can't access return the exact same bare NotFound() -- matching
        // Download()'s own existence-oracle protection. Without this check, any
        // authenticated user of any tenant could learn whether an arbitrary
        // guessed/leaked file path exists elsewhere (200 + sessionId vs 404).
        if (!await _mediator.Send(new CanAccessFileQuery(request.FilePath), ct))
        {
            return NotFound();
        }

        DownloadInfo? info;
        try
        {
            info = await _mediator.Send(new GetDownloadInfoQuery(request.FilePath));
        }
        catch (Exception ex)
        {
            // GetFullPath (Core.Infrastructure.Services.DownloadService) throws
            // SecurityException for a handful of malformed path shapes (embedded
            // colon, leading \\ or //) -- an exception type DomainExceptionHandler
            // does not recognize, so without this catch it propagates to the
            // global exception middleware as an unhandled 500 instead of the 404
            // this endpoint returns for every other "can't resolve this file"
            // outcome. CanAccessFileQuery above already means this is reachable
            // only for a caller who is allowed to see SOME file at this exact
            // path, so the existence-oracle protection is unaffected.
            _logger.LogWarning(
                ex,
                "Failed to resolve download info for '{FilePath}'",
                request.FilePath
            );
            return NotFound();
        }

        if (info is null)
        {
            return NotFound();
        }

        var sessionResult = await _mediator.Send(
            new CreateDownloadSessionCommand(
                request.FilePath,
                TimeSpan.FromHours(request.ExpirationHours ?? 1)
            )
        );
        if (!sessionResult.IsSuccess)
            return this.ErrorResult(sessionResult.Error);

        return Ok(
            new
            {
                sessionId = sessionResult.Value,
                expiresIn = $"{request.ExpirationHours ?? 1} hours",
            }
        );
    }

    /// <summary>
    /// Download using a session ID (no auth required if session valid).
    /// </summary>
    [AllowAnonymous]
    [HttpGet("session/{sessionId}")]
    public async Task<IActionResult> DownloadBySession(string sessionId, CancellationToken ct)
    {
        var filePath = await _mediator.Send(new ValidateSessionQuery(sessionId));
        if (filePath is null)
        {
            return NotFound("Invalid or expired session");
        }

        return await Download(filePath, ct);
    }

    private (long? Start, long? End, bool IsInvalidRange) ParseRangeHeader(long fileSize)
    {
        if (!Request.Headers.TryGetValue("Range", out var rangeHeader))
        {
            return (null, null, false);
        }

        var range = rangeHeader.ToString().Trim();
        if (!range.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
        {
            return (null, null, false);
        }

        var spec = range["bytes=".Length..].Trim();
        if (spec.Contains(','))
        {
            return (null, null, true);
        }

        var parts = spec.Split('-');
        if (parts.Length != 2)
        {
            return (null, null, true);
        }

        long? start = null;
        if (!string.IsNullOrEmpty(parts[0]))
        {
            if (
                !long.TryParse(
                    parts[0].Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedStart
                )
            )
            {
                return (null, null, true);
            }
            start = parsedStart;
        }

        long? end = null;
        if (!string.IsNullOrEmpty(parts[1]))
        {
            if (
                !long.TryParse(
                    parts[1].Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedEnd
                )
            )
            {
                return (null, null, true);
            }
            end = parsedEnd;
        }

        // Reject completely empty range "bytes=-" or empty files
        if ((!start.HasValue && !end.HasValue) || fileSize <= 0)
        {
            return (null, null, true);
        }

        // Handle suffix range (last N bytes): RFC 9110 rejects -0 and clamps N > fileSize to byte 0
        if (!start.HasValue && end.HasValue)
        {
            if (end.Value <= 0)
            {
                return (null, null, true);
            }

            var resolvedStart = Math.Max(0L, fileSize - end.Value);
            return (resolvedStart, fileSize - 1, false);
        }

        var boundedStart = start!.Value;
        var boundedEnd = end.HasValue ? Math.Min(end.Value, fileSize - 1) : fileSize - 1;

        if (boundedStart < 0 || boundedStart >= fileSize || boundedEnd < boundedStart)
        {
            return (null, null, true);
        }

        return (boundedStart, boundedEnd, false);
    }

    /// <summary>
    /// Whether the caller may proceed without holding <c>medias.view</c>.
    /// </summary>
    /// <remarks>
    /// <c>medias.view</c> reads as a media-*library-management* permission
    /// ("View the list of medias and their basic information" --
    /// MediaPermissionProvider), yet until this fix it was also the ONLY thing
    /// gating every authenticated render of a protected asset -- including a
    /// user's own avatar and their own tenant's logo/favicon, via
    /// TenantBrandingProvider/AvatarUpload on the frontend. Both default roles
    /// (the platform SYSTEM_DEFAULT role and every new tenant's own {CODE}_DEFAULT
    /// role) are seeded with zero permissions, so any staff member whose role
    /// wasn't explicitly handed medias.view saw a broken/placeholder image for
    /// their own profile picture and their employer's branding.
    ///
    /// This carves out exactly two low-trust asset classes -- avatars and tenant
    /// branding (<see cref="IsLowTrustMediaPath"/>) -- as viewable by any
    /// authenticated caller, while every other scheme (documents, videos, generic
    /// uploads, etc.) still requires medias.view, same as before.
    ///
    /// Anonymous callers (only reachable here via DownloadBySession's direct
    /// in-process call to <see cref="Download"/>, which never runs through
    /// ASP.NET Core's authorization filter pipeline -- see the DownloadBySession
    /// remarks) are passed through unconditionally: no [PermissionRequired]
    /// attribute has ever gated that path, since attributes are inert for a
    /// direct C# method call rather than a routed request. The real enforcement
    /// there has always been CanAccessFileQuery's own tenant filter, which for an
    /// anonymous caller only ever admits a TenantId == null row -- a row that is
    /// only ever created for an asset meant to be exactly this publicly
    /// reachable (see MediaFile.TenantId's doc comment). Adding a permission
    /// check to that path now would be new behavior, not a fix for anything
    /// reported here.
    /// </remarks>
    private bool CanBypassMediaViewPermission(string filePath)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return true;
        }

        return IsLowTrustMediaPath(filePath) || _currentUser.HasPermission("medias.view");
    }

    /// <summary>
    /// Whether <paramref name="filePath"/> falls under one of the low-trust
    /// avatar/branding schemes (see <see cref="LowTrustMediaPathSegments"/>).
    /// Uses <see cref="MediaFilePathNormalizer"/> -- the same normalization
    /// CanAccessFileQuery applies -- so a Windows-style path, a URL-style path,
    /// and a leading-slash variant all classify identically.
    /// </summary>
    private static bool IsLowTrustMediaPath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || filePath.Any(char.IsControl))
        {
            return false;
        }

        if (HasUnsafeTraversalOrEncoding(filePath))
        {
            return false;
        }

        var normalized = MediaFilePathNormalizer.Normalize(filePath);
        if (string.IsNullOrEmpty(normalized) || HasUnsafeTraversalOrEncoding(normalized))
        {
            return false;
        }

        return LowTrustMediaPathSegments.Any(segment =>
            normalized.StartsWith(segment, StringComparison.OrdinalIgnoreCase)
        );
    }

    private static bool HasUnsafeTraversalOrEncoding(string candidate)
    {
        string unescaped;
        try
        {
            unescaped = Uri.UnescapeDataString(candidate);
        }
        catch (UriFormatException)
        {
            return true;
        }

        // Reject double-encoded or slash-escaped traversal sequences
        if (
            candidate.Contains("%2e", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("%5c", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        foreach (var raw in new[] { candidate, unescaped })
        {
            var segments = raw.Replace('\\', '/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Any(s => s == "." || s == ".."))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Request to create a download session.
/// </summary>
public sealed record CreateDownloadSessionRequest(string FilePath, int? ExpirationHours = null);
