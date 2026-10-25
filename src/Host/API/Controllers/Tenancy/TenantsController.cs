using API.Extensions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;

using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.Commands.TenantDomain;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using global::Identity.Domain.Interfaces;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace API.Controllers;

/// <summary>
/// Tenant management endpoints for hierarchy, settings, permissions, roles, admins, and logo uploads.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Identity")]
[AdminOnly]
public class TenantsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<TenantsController> _logger;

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

    // ═══════════════════════════════════════════════════════════════
    //  DOMAIN MANAGEMENT
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get all domains for a tenant.
    /// </summary>
    [HttpGet("{id}/domains")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantDomainsListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantDomains(string id)
    {
        var result = await _mediator.Send(new GetTenantDomainsQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Add a custom domain to a tenant. Requires Tenancy.CustomDomain.Enabled feature.
    /// </summary>
    [HttpPost("{id}/domains")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddTenantDomain(string id, [FromBody] AddTenantDomainRequest request)
    {
        var result = await _mediator.Send(new AddTenantDomainCommand(
            id, request.Domain, request.RedirectTo, request.RedirectStatusCode));
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetTenantDomains), new { id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update custom domain settings (e.g. redirect target and HTTP status code).
    /// </summary>
    [HttpPut("{id}/domains/{domainId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateTenantDomain(
        string id,
        string domainId,
        [FromBody] UpdateTenantDomainRequest request)
    {
        var result = await _mediator.Send(new UpdateTenantDomainCommand(
            id, domainId, request.RowVersion, request.RedirectTo, request.RedirectStatusCode));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Remove a custom domain from a tenant. Auto-generated domains cannot be removed.
    /// </summary>
    [HttpDelete("{id}/domains/{domainId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new RemoveTenantDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Set a domain as the primary domain for a tenant.
    /// </summary>
    [HttpPut("{id}/domains/{domainId}/primary")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetPrimaryDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new SetPrimaryDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Verify a custom domain's DNS configuration.
    /// </summary>
    [HttpPost("{id}/domains/{domainId}/verify")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new VerifyTenantDomainCommand(id, domainId));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated list of tenants
    /// </summary>
    [HttpGet]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(PagedResult<TenantListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenants(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? parentTenantId = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetTenantsQuery(page, pageSize, search, parentTenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get tenant hierarchy tree
    /// </summary>
    [HttpGet("tree")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantHierarchy([FromQuery] string? rootTenantId = null)
    {
        var query = new GetTenantHierarchyQuery(rootTenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get MY direct children tenants (for /tenants page)
    /// Returns ONLY direct children of the current user's tenant
    /// System admins see root-level tenants
    /// </summary>
    [HttpGet("myChildren")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyChildren(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        [FromQuery] string? search = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetMyChildrenQuery(page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get MY tenant AND all children tenants (for Admin Transfer dialog)
    /// Returns current user's tenant + all descendants for transfer targets
    /// System admins get a "System" pseudo-tenant option (null ID = Super Admin)
    /// </summary>
    [HttpGet("myTenantAndChildren")]
    [PermissionRequired("admins.transfer")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantAndChildren([FromQuery] string? search = null)
    {
        var query = new GetMyTenantAndChildrenQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get available permissions for creating a child tenant
    /// - If parentId is null: returns current user's tenant permissions (or all for system admin)
    /// - If parentId is set: returns that parent tenant's permissions
    /// </summary>
    [HttpGet("creation-permissions")]
    [PermissionRequired("tenants.create")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCreationPermissions(
        [FromQuery] string? parentId = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetAvailablePermissionsForTenantCreationQuery(
            ParentTenantId: parentId,
            Search: search
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get permissions available to a specific tenant
    /// Used by RolePermissionsDialog to show only tenant's available permissions
    /// </summary>
    [HttpGet("{id}/permissions")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantPermissions(
        string id,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantPermissionsQuery(TenantId: id, Search: search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get permissions available to a specific tenant grouped by Module → Category.
    /// Backend-driven hierarchy — zero client-side grouping needed.
    /// Used by RolePermissionsDialog for the permission tree when assigning roles to tenants.
    /// </summary>
    [HttpGet("{id}/permissions/grouped")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<PermissionModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantPermissionsGrouped(
        string id,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantPermissionsGroupedQuery(TenantId: id, Search: search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get direct children of a specific tenant (for sub-tenants tab)
    /// Returns ONLY direct children of the specified parent tenant
    /// </summary>
    [HttpGet("{id}/children")]
    [PermissionRequired("tenants.view_subTenants")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantChildren(string id, [FromQuery] string? search = null)
    {
        var query = new GetTenantChildrenQuery(id, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get tenant by ID. Allows self-tenant inspection with tenants.view_self, or cross-tenant with tenants.view_details.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(TenantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenant(string id)
    {
        var targetTenantId = _idEncryption.TryDecrypt(id);
        if (!targetTenantId.HasValue)
            return NotFound();

        bool isOwnTenant = _currentUser.TenantId.HasValue && _currentUser.TenantId.Value == targetTenantId.Value;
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
    /// Get statistics for a specific tenant (dashboard). Requires dashboard.view for own tenant, or tenants.view_details for administrative cross-tenant inspection.
    /// </summary>
    [HttpGet("{id}/stats")]
    [ProducesResponseType(typeof(TenantStatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantStats(string id)
    {
        var targetTenantId = _idEncryption.TryDecrypt(id);
        if (!targetTenantId.HasValue)
            return NotFound();

        bool isOwnTenant = _currentUser.TenantId.HasValue && _currentUser.TenantId.Value == targetTenantId.Value;
        bool hasAccess = isOwnTenant
            ? (_currentUser.HasPermission("dashboard.view") || _currentUser.HasPermission("tenants.view_details"))
            : (_currentUser.HasPermission("tenants.view_details") && _currentUser.CanAccessTenant(targetTenantId.Value));

        if (!hasAccess)
            return Forbid();

        var query = new GetTenantStatsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get settings for a specific tenant
    /// </summary>
    [HttpGet("{id}/settings")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantSettings(string id)
    {
        var query = new GetTenantSettingsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update settings for a specific tenant
    /// </summary>
    [HttpPut("{id}/settings")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTenantSettings(
        string id,
        [FromBody] UpdateTenantSettingsRequest request
    )
    {
        var command = new UpdateTenantSettingsCommand(
            id,
            request.MaxAdmins,
            request.MaxRoles,
            request.MaxSubTenants,
            request.PasswordMinLength,
            request.PasswordRequireUppercase,
            request.PasswordRequireNumber,
            request.PasswordRequireSpecial,
            request.PasswordExpiryDays,
            request.LoginLockoutThreshold,
            request.LoginLockoutMinutes,
            request.Require2FA,
            request.AuditRetentionDays,
            request.AuditEnabled,
            request.LogoUrl,
            request.PrimaryColor,
            request.CompanyName,
            request.SecondaryColor,
            request.FaviconUrl,
            request.LoginHeadline,
            request.LoginSubtitle,
            request.IdentityProviderMode,
            // Customization system
            request.LoginBrandingJson,
            request.DashboardThemeJson,
            request.AllowedLayoutsJson,
            request.AllowAdminThemeOverride,
            request.AllowedAdminSettingsJson,
            request.DraftBrandingJson,
            request.LoginTextOverridesJson,
            request.CustomFeaturesJson,
            request.SlotConfigJson,
            request.TermsOfServiceUrl,
            request.PrivacyPolicyUrl,
            VenueOperatorScopeMode: request.VenueOperatorScopeMode
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get count of descendant tenants (children + grandchildren etc.)
    /// Used for cascade delete warning
    /// </summary>
    [HttpGet("{id}/descendant-count")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDescendantCount(string id)
    {
        var result = await _mediator.Send(new GetTenantDescendantCountQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get admins for a specific tenant (drill-down)
    /// </summary>
    [HttpGet("{id}/admins")]
    [PermissionRequired("tenants.view_admins")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantAdmins(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetTenantAdminsQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get roles for a specific tenant (drill-down)
    /// </summary>
    [HttpGet("{id}/roles")]
    [PermissionRequired("tenants.view_roles")]
    [ProducesResponseType(typeof(PagedResult<RoleListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantRoles(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetTenantRolesQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new tenant with available permissions, admin user, and optional edition.
    /// Auto-creates {CODE}_SUPER_ADMIN and {CODE}_DEFAULT roles.
    /// Admin receives a secure account setup link via email.
    /// </summary>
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
            AdminEmail: request.AdminEmail,
            AdminUsername: request.AdminUsername,
            AdminFirstName: request.AdminFirstName,
            AdminLastName: request.AdminLastName,
            AdminPhoneNumber: request.AdminPhoneNumber ?? request.AdminPhone,
            EditionId: request.EditionId ?? string.Empty,
            SubscriptionType: request.SubscriptionType,
            Currency: request.Currency,
            PromotionId: request.PromotionId,
            PromoCode: request.PromoCode,
            SkipPayment: request.SkipPayment,
            CountryCode: request.CountryCode,
            TimeZone: request.TimeZone,
            OrganizationType: request.OrganizationType,
            AdminCustomFieldValues: request.AdminCustomFieldValues
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        // ── Assign edition if provided (bridges Identity → Entitlements) ──
        // GAP-EDITION-ROLLBACK FIX: a tenant with an EditionId that fails to assign
        // must NOT be left behind. Without a subscription, no permissions/features/quotas
        // ever resolve (FeatureChecker.IsEnabledAsync fails closed, but GetLimitAsync
        // fails OPEN to -1/unlimited) — a silently-broken, quota-bypassing tenant.
        // On any failure below, roll back everything CreateTenantCommand just created
        // and return an error instead of 201.
        string? subscriptionId = null;
        if (!string.IsNullOrWhiteSpace(request.EditionId))
        {
            // Parse SubscriptionType — if null/empty, pass null so the handler
            // auto-resolves the first type the edition permits.
            // Only hard-reject if the string is non-empty but doesn't match any enum value.
            Entitlements.Domain.Entities.SubscriptionType? subType = null;
            bool typeParseOk = true;
            if (!string.IsNullOrWhiteSpace(request.SubscriptionType))
            {
                typeParseOk = Enum.TryParse<Entitlements.Domain.Entities.SubscriptionType>(
                    request.SubscriptionType, true, out var parsed);
                if (typeParseOk) subType = parsed;
            }

            if (!typeParseOk)
            {
                _logger.LogWarning(
                    "Invalid SubscriptionType '{Type}' for tenant {TenantId}, rolling back tenant creation",
                    request.SubscriptionType, result.Value.TenantId);

                await _mediator.Send(new RollbackTenantCreationCommand(result.Value.TenantId));

                return this.ErrorResult(Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Invalid subscription type '{request.SubscriptionType}'. Tenant was not created."));
            }

            var currency = Enum.TryParse<Core.Domain.Enums.Currency>(request.Currency, true, out var cur)
                ? cur
                : Core.Domain.Enums.Currency.USD;

            var assignCmd = new AssignEditionCommand(
                TenantId: result.Value.TenantId,
                EditionId: request.EditionId,
                Type: subType,
                EndDate: null,
                Currency: currency,
                PromoCode: request.PromoCode,
                PromotionId: request.PromotionId,
                SkipPayment: request.SkipPayment
            );

            var assignResult = await _mediator.Send(assignCmd);
            if (assignResult.IsSuccess)
            {
                subscriptionId = assignResult.Value;
            }
            else
            {
                _logger.LogWarning(
                    "Edition assignment failed for Tenant {TenantId}: {Error} — rolling back tenant creation",
                    result.Value.TenantId, assignResult.Error.Message);

                await _mediator.Send(new RollbackTenantCreationCommand(result.Value.TenantId));

                return this.ErrorResult(assignResult.Error);
            }
        }

        // Return result with subscription ID from edition assignment.
        // EditionAssignmentError is always null here now — any assignment failure
        // above rolls back the tenant and returns an error response instead.
        var finalResult = new CreateTenantResult(
            result.Value.TenantId,
            result.Value.AdminId,
            result.Value.AdminUsername,
            result.Value.AdminEmail,
            result.Value.AccountSetupUrl,
            subscriptionId,
            EditionAssignmentError: null
        );

        return Created($"/api/tenants/{finalResult.TenantId}", finalResult);
    }

    /// <summary>
    /// Update a tenant
    /// </summary>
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
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a tenant (soft delete)
    /// Supports cascade deletion of descendant tenants (requires tenants.cascade_delete permission)
    /// </summary>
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
    /// Update a tenant's available permissions
    /// </summary>
    [HttpPut("{id}/permissions")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateTenantPermissions(
        string id,
        [FromBody] UpdateTenantPermissionsRequest request
    )
    {
        var command = new UpdateTenantPermissionsCommand(id, request.PermissionIds);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Upload tenant logo
    /// </summary>
    [HttpPost("{id}/logo")]
    [Consumes("multipart/form-data")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadLogo(string id, IFormFile file)
    {
        // Raw parameter guard — no mediator call yet, result.Error not involved.
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { error = "No file uploaded" });
        }

        using var stream = file.OpenReadStream();
        var command = new UploadTenantLogoCommand(id, stream, file.FileName, file.Length);

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { url = result.Value })
            : this.ErrorResult(result.Error);
    }

}
