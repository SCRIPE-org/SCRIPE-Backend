using API.Extensions;
using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Media.Application.Commands;
using Media.Application.DTOs;
using Media.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Core.Application.Abstractions;

namespace API.Controllers;

/// <summary>
/// Medias management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Media")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class MediasController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;

    public MediasController(ISender mediator, ICurrentUser currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get paginated list of medias
    /// </summary>
    [HttpGet]
    [PermissionRequired("medias.view")]
    [ProducesResponseType(typeof(PagedResult<MediasListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMedias(
                [FromQuery] int page = 1,
                [FromQuery] int pageSize = 20,
                [FromQuery] string? search = null,
                CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetMediasQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
        ? Ok(result.Value)
        : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get medias by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("medias.view")]
    [ProducesResponseType(typeof(MediasResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMedias(string id, CancellationToken ct = default)
    {
        var query = new GetMediasByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
        ? Ok(result.Value)
        : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new medias
    /// </summary>
    [HttpPost]
    [PermissionRequired("medias.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateMedias(
          [FromBody] CreateMediasRequest request,
          CancellationToken ct = default)
    {
        var command = new CreateMediasCommand(
        request.Name,
        request.Description
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/medias/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Update a medias
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("medias.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMedias(
          string id,
          [FromBody] UpdateMediasRequest request,
          CancellationToken ct = default)
    {
        var command = new UpdateMediasCommand(
        id,
        request.Name,
        request.Description,
        request.IsActive ?? true
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a medias (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("medias.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMedias(string id, CancellationToken ct = default)
    {
        var command = new DeleteMediasCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? NoContent()
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Start a new chunked upload session.
    ///
    /// <para>
    /// Optionally attach the completed file to a record by sending both
    /// <c>ownerEntityTypeKey</c> and <c>ownerEntityId</c> — the same optional owner pair
    /// <c>UploadsController</c>'s <c>/uploads/image</c> and <c>/uploads/video</c> accept, on
    /// the same terms: omit both for a library-style asset (today's behaviour, unchanged);
    /// supply both to attach the file, validated by
    /// <see cref="StartUploadSessionCommandHandler"/> before this call returns and carried
    /// through the session to the <c>MediaFile</c> row <see cref="UploadChunkCommand"/> creates
    /// when the last chunk lands.
    /// </para>
    /// </summary>
    [HttpPost("upload/session")]
    [PermissionRequired("medias.create")]
    [ProducesResponseType(typeof(StartUploadSessionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> StartUploadSession(
        [FromBody] StartUploadSessionRequest request,
        CancellationToken ct = default)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var command = new StartUploadSessionCommand(
            tenantId,
            request.Name,
            request.ContentType,
            request.Size,
            request.TotalChunks,
            request.FolderId,
            request.OwnerEntityTypeKey,
            request.OwnerEntityId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Upload a chunk of a file in an upload session
    /// </summary>
    [HttpPost("upload/chunk")]
    [PermissionRequired("medias.create")]
    [RequestSizeLimit(10_000_000)] // 10MB chunk limit
    [ProducesResponseType(typeof(UploadChunkResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadChunk(
        [FromForm] string sessionId,
        [FromForm] int chunkIndex,
        IFormFile file,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(sessionId, out var sessionGuid))
        {
            return this.BadRequestError("Invalid session ID format.", ErrorCodes.InvalidFormat);
        }

        if (file == null || file.Length == 0)
        {
            return this.BadRequestError("No file data received.");
        }

        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, ct);
        var chunkData = memoryStream.ToArray();

        var command = new UploadChunkCommand(sessionGuid, chunkIndex, chunkData);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }
}

/// <summary>Request body for <see cref="MediasController.StartUploadSession"/>.</summary>
/// <param name="Name">Original file name.</param>
/// <param name="ContentType">MIME content type of the file being uploaded.</param>
/// <param name="Size">Declared total size in bytes, checked against edition limits.</param>
/// <param name="TotalChunks">Number of chunks the client will upload.</param>
/// <param name="FolderId">Optional Media folder to file the completed upload under.</param>
/// <param name="OwnerEntityTypeKey">
/// Optional owner pair (P-2) — see <see cref="MediasController.StartUploadSession"/>. A key
/// registered in <c>IEntityTypeRegistry</c>, or null/omitted for a library-style asset.
/// </param>
/// <param name="OwnerEntityId">The owning record's ENCRYPTED id, required together with <paramref name="OwnerEntityTypeKey"/>.</param>
/// <summary>
/// Represents the StartUploadSessionRequest type.
/// </summary>
public sealed record StartUploadSessionRequest(
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId,
    string? OwnerEntityTypeKey = null,
    string? OwnerEntityId = null
);
