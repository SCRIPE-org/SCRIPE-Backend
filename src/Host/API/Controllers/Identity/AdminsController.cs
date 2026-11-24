using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.Queries.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// Admin management endpoints for CRUD, roles, bulk operations, impersonation, and transfers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("admins")]
[EnableRateLimiting("per-user")]
public sealed partial class AdminsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IStreamSender _streamSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IOptions<BrandingSettings>? _brandingOptions;

    /// <summary>Initializes a new instance of <see cref="AdminsController"/>.</summary>
    public AdminsController(
        ISender mediator,
        IStreamSender streamSender,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IOptions<BrandingSettings>? brandingOptions = null
    )
    {
        _mediator = mediator;
        _streamSender = streamSender;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _brandingOptions = brandingOptions;
    }

    /// <summary>
    /// Get paginated list of admins based on user's data scope
    /// </summary>
    [HttpGet]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdmins(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetAdminsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get admins for a specific tenant by tenant ID
    /// </summary>
    [HttpGet("byTenantId/{tenantId}")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAdminsByTenantId(
        string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetAdminsByTenantIdQuery(tenantId, page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get admins belonging to the current user's tenant
    /// Returns error if user is not associated with any tenant
    /// </summary>
    [HttpGet("current-tenant")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetCurrentTenantAdmins(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCurrentTenantAdminsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get admin by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAdmin(string id)
    {
        var query = new GetAdminByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get admin's assigned roles
    /// </summary>
    [HttpGet("{id}/roles")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(List<AdminRoleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAdminRoles(string id)
    {
        var query = new GetAdminRolesQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Diagnostic endpoint returning an administrator's resolved post-login landing decision
    /// and candidate role trace for a target context.
    /// </summary>
    /// <param name="id">The encrypted administrator identifier.</param>
    /// <param name="tenantContextId">Optional encrypted tenant identifier to simulate context switching.</param>
    /// <param name="workspaceKey">Optional workspace key to filter per-workspace entry start-page diagnostics.</param>
    /// <returns>Explainability diagnostics containing landing resolution and candidate traces.</returns>
    [HttpGet("{id}/effective-landing")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(EffectiveLandingDiagnosticResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEffectiveLanding(
        string id,
        [FromQuery] string? tenantContextId = null,
        [FromQuery] string? workspaceKey = null
    )
    {
        var result = await _mediator.Send(
            new GetAdminEffectiveLandingQuery(id, tenantContextId, workspaceKey)
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Stream all admins matching the filter as Server-Sent Events (NDJSON).
    /// Uses AstraFlow.Mediator IStreamQuery for zero-buffer, cancellation-aware streaming.
    /// Each SSE event is one AdminListResponse JSON object.
    /// </summary>
    /// <remarks>
    /// Connect with <c>Accept: text/event-stream</c>.
    /// Stream ends naturally when all admins are yielded or client disconnects.
    /// </remarks>
    [HttpGet("stream")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(IAsyncEnumerable<AdminListResponse>), StatusCodes.Status200OK)]
    public async IAsyncEnumerable<AdminListResponse> StreamAdmins(
        [FromQuery] string? Search,
        [FromQuery] bool? IsActive,
        [FromQuery] bool? IsSuperAdmin,
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? TenantId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        var query = new StreamAdminsQuery(
            TenantId: TenantId,
            Search: Search,
            IsActive: IsActive,
            IsSuperAdmin: IsSuperAdmin
        );

        await foreach (var admin in _streamSender.CreateStream(query, cancellationToken))
        {
            yield return admin;
        }
    }
}
