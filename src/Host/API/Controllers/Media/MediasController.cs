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
            : BadRequest(new { error = result.Error.Message });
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
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new medias
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("medias.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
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
                        return result.Error.Type switch
                        {
                        ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                        _ => BadRequest(new { error = result.Error.Message }),
                        };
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
                              return result.Error.Type switch
                              {
                              ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                              ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                              _ => BadRequest(new { error = result.Error.Message }),
                              };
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
                                      : NotFound(new { error = result.Error.Message });
                              }

                              /// <summary>
                              /// Start a new chunked upload session
                              /// </summary>
                              [HttpPost("upload/session")]
                              [PermissionRequired("medias.create")]
                              [ProducesResponseType(typeof(StartUploadSessionResult), StatusCodes.Status200OK)]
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
                                      request.FolderId
                                  );

                                  var result = await _mediator.Send(command, ct);
                                  return result.IsSuccess
                                      ? Ok(result.Value)
                                      : BadRequest(new { error = result.Error.Message });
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
                                      return BadRequest(new { error = "Invalid session ID format." });
                                  }

                                  if (file == null || file.Length == 0)
                                  {
                                      return BadRequest(new { error = "No file data received." });
                                  }

                                  using var memoryStream = new MemoryStream();
                                  await file.CopyToAsync(memoryStream, ct);
                                  var chunkData = memoryStream.ToArray();

                                  var command = new UploadChunkCommand(sessionGuid, chunkIndex, chunkData);
                                  var result = await _mediator.Send(command, ct);

                                  return result.IsSuccess
                                      ? Ok(result.Value)
                                      : BadRequest(new { error = result.Error.Message });
                              }
}

public sealed record StartUploadSessionRequest(
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId
);
