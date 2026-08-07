using Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;
using API.Extensions;
using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Public client-facing endpoints for tenant storefronts.
///
/// DESIGN DECISION: These endpoints are ISOLATED from admin endpoints.
///   - No [Authorize] — anonymous access for plan browsing
///   - No encrypted tenant ID in URLs — uses public tenant code
///   - Minimal response surface — no internal IDs, no audit fields
///   - Separate controller to allow independent rate-limiting and future
///     per-client-app filtering (e.g., show different plans per app key)
///
/// Route prefix: /api/v1/public/...
/// This makes the boundary crystal clear in API documentation.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/public")]
[BelongsToModule("Entitlements")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public class PublicStorefrontController : ControllerBase
{
    private readonly ISender _mediator;

    public PublicStorefrontController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════════
    // PUBLIC PLAN BROWSING
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get all published, public plans for a tenant by their unique code.
    /// Used by tenant client apps (storefronts) to display pricing pages.
    /// Returns tenant info + plan list with features and prices.
    /// </summary>
    /// <param name="tenantCode">The tenant's unique public code (e.g., "acme-corp")</param>
    /// <param name="ct"></param>
    [HttpGet("tenants/{tenantCode}/plans")]
    [ProducesResponseType(typeof(PublicTenantPlansPageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicPlans(
        string tenantCode,
        CancellationToken ct = default)
    {
        var acceptLang = Request.Headers["Accept-Language"].ToString();
        var lang = acceptLang.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
        var query = new GetPublicTenantPlansQuery(tenantCode, lang);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }
}
