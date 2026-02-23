using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Chunked file upload endpoints with session-based tracking.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/uploads")]
[Authorize]
[BelongsToModule("Identity")]
public class UploadsController : ControllerBase
{
    private readonly IUploadService _uploadService;

    public UploadsController(IUploadService uploadService)
    {
        _uploadService = uploadService;
    }

    /// <summary>
    /// Initialize a new file upload session
    /// </summary>
    [HttpPost("init")]
    public async Task<IActionResult> InitializeUpload([FromBody] InitUploadRequest request)
    {
        // Scheme determines file category (image, video, document, etc.)
        // If not provided, default to "document"
        var category = string.IsNullOrEmpty(request.Scheme) ? "document" : request.Scheme;

        var uploadId = await _uploadService.InitializeUploadAsync(
            request.FileName,
            request.FileSize,
            category
        );

        return Ok(new { uploadId });
    }

    /// <summary>
    /// Upload a file chunk
    /// </summary>
    [HttpPost("{uploadId}/chunk")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadChunk(
        string uploadId,
        [FromForm] UploadChunkRequest request
    )
    {
        if (request.Chunk == null || request.Chunk.Length == 0)
            return BadRequest("Invalid chunk");

        using var stream = request.Chunk.OpenReadStream();
        await _uploadService.UploadChunkAsync(uploadId, stream, request.Offset);

        return Ok();
    }

    /// <summary>
    /// Get upload status
    /// </summary>
    [HttpGet("{uploadId}")]
    public async Task<IActionResult> GetStatus(string uploadId)
    {
        var status = await _uploadService.GetUploadStatusAsync(uploadId);
        if (status == null)
            return NotFound();

        return Ok(status);
    }
}

public record InitUploadRequest(string FileName, long FileSize, string? Scheme = "document");

public record UploadChunkRequest(IFormFile Chunk, long Offset);
