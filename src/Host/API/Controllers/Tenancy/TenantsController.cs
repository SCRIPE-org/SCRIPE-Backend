using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using global::Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace API.Controllers;

/// <summary>
/// Tenant management endpoints for hierarchy, settings, permissions, roles, users, and logo uploads.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Identity")]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed partial class TenantsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<TenantsController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantsController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
    /// <param name="currentUser">The current authenticated user accessor.</param>
    /// <param name="logger">The controller logger instance.</param>
    public TenantsController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILogger<TenantsController> logger
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>
    /// Gets a paginated list of tenants with optional search and parent filtering.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional search filter.</param>
    /// <param name="parentTenantId">Optional encrypted parent tenant identifier.</param>
    /// <param name="sortBy">Optional allowlisted column sort key.</param>
    /// <param name="sortDirection">Optional sort direction (<c>asc</c> or <c>desc</c>).</param>
    /// <returns>A paginated list of tenants.</returns>
    [HttpGet]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(PagedResult<TenantListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenants(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? parentTenantId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetTenantsQuery(
            page,
            pageSize,
            search,
            parentTenantId,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a tenant by ID. Allows self-tenant inspection with tenants.view_self, or cross-tenant with tenants.view_details.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <returns>The tenant details response.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(TenantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenant(string id)
    {
        var targetTenantId = _idEncryption.TryDecrypt(id);
        if (!targetTenantId.HasValue)
            return NotFound();

        bool isOwnTenant =
            _currentUser.TenantId.HasValue && _currentUser.TenantId.Value == targetTenantId.Value;
        bool hasSelfView = _currentUser.HasPermission("tenants.view_self");
        bool hasDetailsView = _currentUser.HasPermission("tenants.view_details");

        if (isOwnTenant)
        {
            if (!hasSelfView && !hasDetailsView)
                return Forbid();
        }
        else
        {
            if (!hasDetailsView || !_currentUser.CanAccessTenant(targetTenantId.Value))
                return Forbid();
        }

        var query = new GetTenantByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets dashboard statistics for a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <returns>The tenant statistics summary.</returns>
    [HttpGet("{id}/stats")]
    [ProducesResponseType(typeof(TenantStatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantStats(string id)
    {
        var targetTenantId = _idEncryption.TryDecrypt(id);
        if (!targetTenantId.HasValue)
            return NotFound();

        bool isOwnTenant =
            _currentUser.TenantId.HasValue && _currentUser.TenantId.Value == targetTenantId.Value;
        bool hasAccess = isOwnTenant
            ? (
                _currentUser.HasPermission("dashboard.view")
                || _currentUser.HasPermission("tenants.view_details")
            )
            : (
                _currentUser.HasPermission("tenants.view_details")
                && _currentUser.CanAccessTenant(targetTenantId.Value)
            );

        if (!hasAccess)
            return Forbid();

        var query = new GetTenantStatsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new tenant with available permissions, an initial operational user, and an optional edition.
    /// </summary>
    /// <param name="request">The tenant creation payload.</param>
    /// <returns>The created tenant summary and setup details.</returns>
    [HttpPost]
    [PermissionRequired("tenants.create")]
    [ProducesResponseType(typeof(CreateTenantResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateTenant([FromBody] CreateTenantRequest request)
    {
        var command = new CreateTenantCommand(
            Name: request.Name,
            Code: request.Code,
            ParentTenantId: request.ParentTenantId,
            Description: request.Description,
            Address: request.Address,
            UserEmail: request.UserEmail,
            OperationalUsername: request.OperationalUsername,
            UserFirstName: request.UserFirstName,
            UserLastName: request.UserLastName,
            UserPhoneNumber: request.UserPhoneNumber ?? request.UserPhone,
            EditionId: request.EditionId ?? string.Empty,
            SubscriptionType: request.SubscriptionType,
            Currency: request.Currency,
            PromotionId: request.PromotionId,
            PromoCode: request.PromoCode,
            SkipPayment: request.SkipPayment,
            CountryCode: request.CountryCode,
            TimeZone: request.TimeZone,
            OrganizationType: request.OrganizationType,
            UserCustomFieldValues: request.UserCustomFieldValues,
            AssignEditionOnCreate: true
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(result, $"/api/tenants/{result.Value.TenantId}");
    }

    /// <summary>
    /// Updates an existing tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The tenant update payload.</param>
    /// <returns>No content when the tenant is updated.</returns>
    [HttpPut("{id}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTenant(string id, [FromBody] UpdateTenantRequest request)
    {
        var command = new UpdateTenantCommand(
            id,
            request.Name,
            request.Description,
            request.Address,
            request.IsActive ?? true,
            request.CountryCode,
            request.TimeZone
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Soft-deletes a tenant with optional cascade deletion of descendant tenants.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="cascadeChildren">Whether to cascade deletion to descendant tenants.</param>
    /// <returns>No content when the tenant is deleted.</returns>
    [HttpDelete("{id}")]
    [PermissionRequired("tenants.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteTenant(
        string id,
        [FromQuery] bool cascadeChildren = false
    )
    {
        var command = new DeleteTenantCommand(id, cascadeChildren);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Uploads a new logo image for a tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="file">The uploaded logo image file.</param>
    /// <returns>An object containing the stored logo URL.</returns>
    [HttpPost("{id}/logo"), EnableRateLimiting("mutation-api")]
    [Consumes("multipart/form-data")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadLogo(string id, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return this.BadRequestError("No file uploaded");
        }

        using var stream = file.OpenReadStream();
        var command = new UploadTenantLogoCommand(id, stream, file.FileName, file.Length);

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result, url => new { url });
    }
}
