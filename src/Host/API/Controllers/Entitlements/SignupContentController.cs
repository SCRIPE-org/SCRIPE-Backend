using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;
using Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;
using Entitlements.Application.Commands.SignupContent.DeleteSignupCustomerLogo;
using Entitlements.Application.Commands.SignupContent.DeleteSignupTrustMark;
using Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;
using Entitlements.Application.Commands.SignupContent.ReorderSignupTrustMarks;
using Entitlements.Application.Commands.SignupContent.SetSignupContentMode;
using Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;
using Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;
using Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;
using Entitlements.Application.Queries.SignupContent;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Admin API for managing the signup welcome screen content and trust signals.
///
/// Endpoints:
///   GET    /api/v1/signup/content                 → Full admin content payload
///   PUT    /api/v1/signup/content/mode            → Set content mode (Seeded|Live)
///   PUT    /api/v1/signup/content/welcome         → Upsert welcome copy
///   POST   /api/v1/signup/content/trust-marks     → Create trust mark
///   PUT    /api/v1/signup/content/trust-marks/{id} → Update trust mark
///   DELETE /api/v1/signup/content/trust-marks/{id} → Soft-delete trust mark
///   PUT    /api/v1/signup/content/trust-marks/reorder → Reorder trust marks
///   POST   /api/v1/signup/content/logos           → Create customer logo
///   PUT    /api/v1/signup/content/logos/{id}      → Update customer logo
///   DELETE /api/v1/signup/content/logos/{id}      → Soft-delete customer logo
///   PUT    /api/v1/signup/content/logos/reorder   → Reorder customer logos
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/signup/content")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Entitlements")]
public class SignupContentController : ControllerBase
{
    private readonly ISender _mediator;

    public SignupContentController(ISender mediator) => _mediator = mediator;

    // ── Read ───────────────────────────────────────────────────────────────────

    /// <summary>Get the full admin signup content payload (mode + all content rows).</summary>
    [HttpGet]
    [PermissionRequired("signup_content.view")]
    public async Task<IActionResult> GetContent(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAdminSignupContentQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    // ── Mode ───────────────────────────────────────────────────────────────────

    /// <summary>Switch between Seeded (placeholder) and Live (real data) mode.</summary>
    [HttpPut("mode")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> SetMode(
        [FromBody] SetModeRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new SetSignupContentModeCommand(body.Mode), ct);
        return result.IsSuccess ? Ok(new { success = true }) : BadRequest(result.Error);
    }

    // ── Welcome Content ────────────────────────────────────────────────────────

    /// <summary>Upsert the default welcome screen copy.</summary>
    [HttpPut("welcome")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> UpdateWelcome(
        [FromBody] UpdateWelcomeRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new UpdateSignupWelcomeContentCommand(
            HeadlineEn: body.HeadlineEn,
            HeadlineAr: body.HeadlineAr,
            SubcopyEn: body.SubcopyEn,
            SubcopyAr: body.SubcopyAr,
            CtaLabelEn: body.CtaLabelEn,
            CtaLabelAr: body.CtaLabelAr,
            TrustedByCount: body.TrustedByCount,
            TrustedByLabelEn: body.TrustedByLabelEn,
            TrustedByLabelAr: body.TrustedByLabelAr
        ), ct);
        return result.IsSuccess ? Ok(new { success = true }) : BadRequest(result.Error);
    }

    // ── Trust Marks ────────────────────────────────────────────────────────────

    /// <summary>Create a new trust mark.</summary>
    [HttpPost("trust-marks")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> CreateTrustMark(
        [FromBody] CreateTrustMarkRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new CreateSignupTrustMarkCommand(
            Key: body.Key,
            Kind: body.Kind,
            LabelEn: body.LabelEn,
            LabelAr: body.LabelAr,
            IconKey: body.IconKey,
            AssetUrl: body.AssetUrl,
            IsRealData: body.IsRealData
        ), ct);

        if (!result.IsSuccess) return BadRequest(result.Error);
        return Created($"/api/v1/signup/content/trust-marks/{result.Value}",
            new { id = result.Value });
    }

    /// <summary>Update an existing trust mark.</summary>
    [HttpPut("trust-marks/{id}")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> UpdateTrustMark(
        string id,
        [FromBody] UpdateTrustMarkRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new UpdateSignupTrustMarkCommand(
            Id: id,
            Kind: body.Kind,
            LabelEn: body.LabelEn,
            LabelAr: body.LabelAr,
            IconKey: body.IconKey,
            AssetUrl: body.AssetUrl,
            IsRealData: body.IsRealData
        ), ct);

        if (!result.IsSuccess)
        {
            return result.Error?.Code == "trust_mark_not_found"
                ? NotFound(result.Error)
                : BadRequest(result.Error);
        }
        return Ok(new { success = true });
    }

    /// <summary>Soft-delete a trust mark (system marks are protected).</summary>
    [HttpDelete("trust-marks/{id}")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> DeleteTrustMark(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteSignupTrustMarkCommand(id), ct);
        if (!result.IsSuccess)
        {
            return result.Error?.Code == "trust_mark_not_found"
                ? NotFound(result.Error)
                : BadRequest(result.Error);
        }
        return NoContent();
    }

    /// <summary>Reorder trust marks.</summary>
    [HttpPut("trust-marks/reorder")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> ReorderTrustMarks(
        [FromBody] ReorderRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ReorderSignupTrustMarksCommand(body.OrderedIds), ct);
        return result.IsSuccess ? NoContent() : BadRequest(result.Error);
    }

    // ── Customer Logos ─────────────────────────────────────────────────────────

    /// <summary>Create a new customer logo.</summary>
    [HttpPost("logos")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> CreateLogo(
        [FromBody] CreateLogoRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new CreateSignupCustomerLogoCommand(
            Key: body.Key,
            Name: body.Name,
            AssetUrl: body.AssetUrl,
            IsRealData: body.IsRealData
        ), ct);

        if (!result.IsSuccess) return BadRequest(result.Error);
        return Created($"/api/v1/signup/content/logos/{result.Value}",
            new { id = result.Value });
    }

    /// <summary>Update a customer logo.</summary>
    [HttpPut("logos/{id}")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> UpdateLogo(
        string id,
        [FromBody] UpdateLogoRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new UpdateSignupCustomerLogoCommand(
            Id: id,
            Name: body.Name,
            AssetUrl: body.AssetUrl,
            IsRealData: body.IsRealData
        ), ct);

        if (!result.IsSuccess)
        {
            return result.Error?.Code == "logo_not_found"
                ? NotFound(result.Error)
                : BadRequest(result.Error);
        }
        return Ok(new { success = true });
    }

    /// <summary>Soft-delete a customer logo (system logos are protected).</summary>
    [HttpDelete("logos/{id}")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> DeleteLogo(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteSignupCustomerLogoCommand(id), ct);
        if (!result.IsSuccess)
        {
            return result.Error?.Code == "logo_not_found"
                ? NotFound(result.Error)
                : BadRequest(result.Error);
        }
        return NoContent();
    }

    /// <summary>Reorder customer logos.</summary>
    [HttpPut("logos/reorder")]
    [PermissionRequired("signup_content.manage")]
    public async Task<IActionResult> ReorderLogos(
        [FromBody] ReorderRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ReorderSignupCustomerLogosCommand(body.OrderedIds), ct);
        return result.IsSuccess ? NoContent() : BadRequest(result.Error);
    }
}

// ── Request DTOs ──────────────────────────────────────────────────────────────

public sealed record SetModeRequest(string Mode);

public sealed record UpdateWelcomeRequest(
    string HeadlineEn,
    string HeadlineAr,
    string SubcopyEn,
    string SubcopyAr,
    string CtaLabelEn,
    string CtaLabelAr,
    int TrustedByCount,
    string TrustedByLabelEn,
    string TrustedByLabelAr
);

public sealed record CreateTrustMarkRequest(
    string Key,
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey = null,
    string? AssetUrl = null,
    bool IsRealData = false
);

public sealed record UpdateTrustMarkRequest(
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey = null,
    string? AssetUrl = null,
    bool IsRealData = false
);

public sealed record CreateLogoRequest(
    string Key,
    string Name,
    string AssetUrl,
    bool IsRealData = false
);

public sealed record UpdateLogoRequest(
    string Name,
    string AssetUrl,
    bool IsRealData = false
);

public sealed record ReorderRequest(IReadOnlyList<string> OrderedIds);
