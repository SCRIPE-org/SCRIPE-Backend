using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;
using Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;
using Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitionsGrouped;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant Feature Definition management — the Feature Catalog for Tier 2 plans.
/// Admin-only: tenants manage their own feature definitions.
/// TenantId resolved from JWT context.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenant-feature-definitions")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("tenant_feature_definitions")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TenantFeatureDefinitionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public TenantFeatureDefinitionsController(
        ISender mediator,
        ICurrentUser currentUser,
        IIdEncryptionService enc
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _enc = enc;
    }

    private string GetEncryptedTenantId()
    {
        var tenantId =
            _currentUser.EffectiveTenantId
            ?? throw new UnauthorizedAccessException("No tenant context available.");
        return _enc.Encrypt(tenantId);
    }

    /// <summary>Get paginated feature definitions.</summary>
    [HttpGet]
    [PermissionRequired("tenant_feature_definitions.view")]
    [ProducesResponseType(
        typeof(PagedResult<TenantFeatureDefinitionListResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantFeatureDefinitionsQuery(
            GetEncryptedTenantId(),
            page,
            Math.Min(pageSize, 100),
            search,
            category
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get all active feature definitions (dropdown/picker).</summary>
    [HttpGet("active")]
    [PermissionRequired("tenant_feature_definitions.view")]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetActive(CancellationToken ct = default)
    {
        var query = new GetActiveTenantFeatureDefinitionsQuery(GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get all active feature definitions grouped by Category.
    /// Backend-driven grouping — zero client-side useMemo/reduce needed.
    /// Used by FeaturesTab (assigned features view) and FeatureCatalogPicker (add feature dialog).
    /// </summary>
    [HttpGet("active/grouped")]
    [PermissionRequired("tenant_feature_definitions.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<TenantFeatureDefinitionCategoryGroupResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetActiveGrouped(CancellationToken ct = default)
    {
        var query = new GetActiveTenantFeatureDefinitionsGroupedQuery(GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a feature definition by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenant_feature_definitions.view")]
    [ProducesResponseType(typeof(TenantFeatureDefinitionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetTenantFeatureDefinitionByIdQuery(id, GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new feature definition.</summary>
    [HttpPost]
    [PermissionRequired("tenant_feature_definitions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTenantFeatureDefinitionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateTenantFeatureDefinitionCommand(
            GetEncryptedTenantId(),
            request.Key,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.ValueType,
            request.DefaultValue,
            request.Category,
            request.Description,
            request.SortOrder
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created(
            $"/api/v1/tenant-feature-definitions/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>Update a feature definition.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenant_feature_definitions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateTenantFeatureDefinitionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTenantFeatureDefinitionCommand(
            id,
            GetEncryptedTenantId(),
            request.Key,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.ValueType,
            request.DefaultValue,
            request.Category,
            request.Description,
            request.SortOrder,
            request.IsActive
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }

    /// <summary>Delete a feature definition. Blocked if referenced by plans.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("tenant_feature_definitions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteTenantFeatureDefinitionCommand(id, GetEncryptedTenantId());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }
}
