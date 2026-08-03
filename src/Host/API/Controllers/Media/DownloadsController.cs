
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using AstraFlow.Mediator;
using global::Media.Application.Queries;

namespace API.Controllers;

/// <summary>
/// File download endpoints with resumable download support.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Media")]
[Authorize]
public class DownloadsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILogger<DownloadsController> _logger;

    public DownloadsController(
        ISender mediator,
        ILogger<DownloadsController> logger
    )
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Download a file by path.
    /// </summary>
    /// <remarks>
    /// Requires <c>medias.view</c> and, separately, that the file belongs to the
    /// caller's tenant. Authentication alone used to be enough here, which made
    /// this endpoint a way around the properly-gated MediasController: uploads
    /// are stored flat as <c>{guid}.{ext}</c>, so possession of a path — from a
    /// shared link, a log, or a forwarded URL — was full authorization.
    /// A file outside the caller's tenant returns 404, not 403, so the response
    /// does not confirm that the path exists.
    /// </remarks>
    [HttpGet("{*filePath}")]
    [PermissionRequired("medias.view")]
    public async Task<IActionResult> Download(string filePath, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return BadRequest("File path is required");
        }

        if (!await _mediator.Send(new CanAccessFileQuery(filePath), ct))
        {
            _logger.LogWarning(
                "Denied download of '{FilePath}' — not visible to the caller's tenant",
                filePath);
            return NotFound();
        }

        var info = await _mediator.Send(new GetDownloadInfoQuery(filePath));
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
        var (rangeStart, rangeEnd) = ParseRangeHeader(info.FileSize);

        var stream = await _mediator.Send(new GetFileStreamQuery(filePath, rangeStart, rangeEnd));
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
    [HttpPost("session")]
    [PermissionRequired("medias.view")]
    public async Task<IActionResult> CreateSession(
        [FromBody] CreateDownloadSessionRequest request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(request.FilePath))
        {
            return BadRequest("File path is required");
        }

        // A file that doesn't exist and a file the caller's tenant can't access
        // return the exact same bare NotFound() -- matching Download()'s own
        // existence-oracle protection. Without the CanAccessFileQuery check, any
        // authenticated user of any tenant could learn whether an arbitrary
        // guessed/leaked file path exists elsewhere (200 + sessionId vs 404).
        var info = await _mediator.Send(new GetDownloadInfoQuery(request.FilePath));
        if (info is null || !await _mediator.Send(new CanAccessFileQuery(request.FilePath), ct))
        {
            return NotFound();
        }

        var sessionResult = await _mediator.Send(new CreateDownloadSessionCommand(
            request.FilePath,
            TimeSpan.FromHours(request.ExpirationHours ?? 1)
        ));
        var sessionId = sessionResult.Value;

        return Ok(new { sessionId, expiresIn = $"{request.ExpirationHours ?? 1} hours" });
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

    private (long? Start, long? End) ParseRangeHeader(long fileSize)
    {
        if (!Request.Headers.TryGetValue("Range", out var rangeHeader))
        {
            return (null, null);
        }

        var range = rangeHeader.ToString();
        if (!range.StartsWith("bytes="))
        {
            return (null, null);
        }

        var parts = range["bytes=".Length..].Split('-');
        if (parts.Length != 2)
        {
            return (null, null);
        }

        long? start = string.IsNullOrEmpty(parts[0]) ? null : long.Parse(parts[0]);
        long? end = string.IsNullOrEmpty(parts[1]) ? null : long.Parse(parts[1]);

        // Handle suffix range (last N bytes)
        if (!start.HasValue && end.HasValue)
        {
            start = fileSize - end.Value;
            end = fileSize - 1;
        }

        return (start, end);
    }
}

/// <summary>
/// Request to create a download session.
/// </summary>
public sealed record CreateDownloadSessionRequest(string FilePath, int? ExpirationHours = null);
