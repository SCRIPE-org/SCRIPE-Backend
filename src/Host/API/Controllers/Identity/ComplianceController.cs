using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Compliance controller — manages GDPR DSRs, consent, retention policies, DPAs,
/// and compliance evidence generation.
///
/// Permissions:
/// - compliance.retention.view / compliance.retention.manage
/// - compliance.dsr.view / compliance.dsr.manage
/// - compliance.consent.view
/// - compliance.dpa.view / compliance.dpa.manage
/// - compliance.evidence.export
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class ComplianceController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IComplianceEvidenceService _evidenceService;

    public ComplianceController(
        IMediator mediator,
        IComplianceEvidenceService evidenceService
    )
    {
        _mediator = mediator;
        _evidenceService = evidenceService;
    }

    // ════════════════════════════════════════════
    //  RETENTION POLICIES
    // ════════════════════════════════════════════

    /// <summary>
    /// Get all retention policies (platform defaults + tenant overrides).
    /// </summary>
    [HttpGet("retention-policies")]
    [PermissionRequired("compliance.retention.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetRetentionPolicies()
    {
        // Will wire to MediatR query in full implementation
        return Ok(new { message = "Retention policies endpoint ready." });
    }

    /// <summary>
    /// Create or update a retention policy for a specific entity type.
    /// </summary>
    [HttpPost("retention-policies")]
    [PermissionRequired("compliance.retention.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult UpsertRetentionPolicy()
    {
        return Ok(new { message = "Retention policy upsert endpoint ready." });
    }

    /// <summary>
    /// Delete a tenant-specific retention policy override.
    /// </summary>
    [HttpDelete("retention-policies/{id}")]
    [PermissionRequired("compliance.retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult DeleteRetentionPolicy(string id)
    {
        return NoContent();
    }

    // ════════════════════════════════════════════
    //  DATA SUBJECT REQUESTS (DSR / GDPR)
    // ════════════════════════════════════════════

    /// <summary>
    /// Get all data subject requests with pagination.
    /// </summary>
    [HttpGet("dsr")]
    [PermissionRequired("compliance.dsr.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetDataSubjectRequests(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null
    )
    {
        return Ok(new { message = "DSR list endpoint ready." });
    }

    /// <summary>
    /// Get a specific DSR by ID.
    /// </summary>
    [HttpGet("dsr/{id}")]
    [PermissionRequired("compliance.dsr.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetDataSubjectRequest(string id)
    {
        return Ok(new { message = "DSR detail endpoint ready." });
    }

    /// <summary>
    /// Submit a new Data Subject Request (GDPR Article 17/20).
    /// </summary>
    [HttpPost("dsr")]
    [PermissionRequired("compliance.dsr.manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult CreateDataSubjectRequest()
    {
        return StatusCode(StatusCodes.Status201Created, new { message = "DSR creation endpoint ready." });
    }

    /// <summary>
    /// Approve or reject a DSR after review.
    /// </summary>
    [HttpPut("dsr/{id}/review")]
    [PermissionRequired("compliance.dsr.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult ReviewDataSubjectRequest(string id)
    {
        return Ok(new { message = "DSR review endpoint ready." });
    }

    // ════════════════════════════════════════════
    //  CONSENT MANAGEMENT
    // ════════════════════════════════════════════

    /// <summary>
    /// Get consent log for a user.
    /// </summary>
    [HttpGet("consent")]
    [PermissionRequired("compliance.consent.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetConsentLog(
        [FromQuery] Guid? userId = null,
        [FromQuery] string? purpose = null
    )
    {
        return Ok(new { message = "Consent log endpoint ready." });
    }

    /// <summary>
    /// Get current consent status for all purposes for a user.
    /// </summary>
    [HttpGet("consent/{userId}/status")]
    [PermissionRequired("compliance.consent.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetConsentStatus(string userId)
    {
        return Ok(new { message = "Consent status endpoint ready." });
    }

    // ════════════════════════════════════════════
    //  DATA PROCESSING AGREEMENTS (DPA)
    // ════════════════════════════════════════════

    /// <summary>
    /// Get all DPAs for the current tenant.
    /// </summary>
    [HttpGet("dpa")]
    [PermissionRequired("compliance.dpa.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetDataProcessingAgreements()
    {
        return Ok(new { message = "DPA list endpoint ready." });
    }

    /// <summary>
    /// Get a specific DPA by ID.
    /// </summary>
    [HttpGet("dpa/{id}")]
    [PermissionRequired("compliance.dpa.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetDpa(string id)
    {
        return Ok(new { message = "DPA detail endpoint ready." });
    }

    /// <summary>
    /// Accept a DPA (digital acceptance with IP recording).
    /// </summary>
    [HttpPost("dpa/{id}/accept")]
    [PermissionRequired("compliance.dpa.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult AcceptDpa(string id)
    {
        return Ok(new { message = "DPA acceptance endpoint ready." });
    }

    // ════════════════════════════════════════════
    //  COMPLIANCE EVIDENCE
    // ════════════════════════════════════════════

    /// <summary>
    /// Get available compliance frameworks and their sections.
    /// </summary>
    [HttpGet("evidence/frameworks")]
    [PermissionRequired("compliance.evidence.export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetFrameworks()
    {
        var frameworks = Enum.GetValues<ComplianceFramework>()
            .Select(f => new
            {
                name = f.ToString(),
                value = (int)f,
                sections = _evidenceService.GetSections(f)
            });

        return Ok(frameworks);
    }

    /// <summary>
    /// Generate and download a compliance evidence package.
    /// </summary>
    [HttpPost("evidence/generate")]
    [PermissionRequired("compliance.evidence.export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GenerateEvidencePackage(
        [FromQuery] ComplianceFramework framework,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to
    )
    {
        if (from >= to)
            return BadRequest(new { error = "From date must be before To date." });

        // Use a dummy tenant ID for now — real implementation reads from JWT
        var tenantId = Guid.NewGuid();
        var period = new DateRange(from, to);

        var package = await _evidenceService.GeneratePackageAsync(framework, tenantId, period);

        return File(package.ZipArchive, "application/zip", package.FileName);
    }

    // ════════════════════════════════════════════
    //  KEY ROTATION STATUS
    // ════════════════════════════════════════════

    /// <summary>
    /// Get current encryption key rotation status.
    /// </summary>
    [HttpGet("encryption/status")]
    [PermissionRequired("compliance.retention.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEncryptionStatus(
        [FromServices] IKeyRotationService keyRotationService
    )
    {
        var status = await keyRotationService.GetStatusAsync();
        return Ok(new
        {
            activeKeyId = keyRotationService.GetActiveKeyId(),
            isRotationOverdue = keyRotationService.IsRotationOverdue(),
            lastRotation = keyRotationService.GetLastRotationDate(),
            rotationStatus = status,
        });
    }
}
