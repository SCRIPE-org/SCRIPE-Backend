using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Admin management endpoints for CRUD, roles, bulk operations, impersonation, and transfers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class AdminsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IStreamSender _streamSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public AdminsController(
        ISender mediator,
        IStreamSender streamSender,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _mediator = mediator;
        _streamSender = streamSender;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get current admin's profile
    /// </summary>
    [HttpGet("me")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMe()
    {
        var query = new GetCurrentAdminQuery();
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Unauthorized => Unauthorized(
                    ErrorResponse.FromError(result.Error)
                ),
                _ => NotFound(ErrorResponse.FromError(result.Error)),
            };
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Update current admin's own profile (self-service)
    /// </summary>
    [HttpPut("me")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileRequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new UpdateMyProfileCommand(
            id,
            request.FirstName,
            request.LastName,
            request.PhoneNumber
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Upload or replace current admin's profile avatar
    /// </summary>
    [HttpPost("me/avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(3 * 1024 * 1024)] // 3MB max request
    public async Task<IActionResult> UploadAvatar(IFormFile image)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        if (image == null || image.Length == 0)
            return BadRequest(new { error = "No image file provided" });

        await using var stream = image.OpenReadStream();
        var command = new UpdateAdminAvatarCommand(id, stream, image.FileName);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { imageUrl = result.Value })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Remove current admin's profile avatar
    /// </summary>
    [HttpDelete("me/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar()
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RemoveAdminAvatarCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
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
        pageSize = Math.Min(pageSize, 100);
        var query = new GetAdminsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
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
        pageSize = Math.Min(pageSize, 100);
        var query = new GetAdminsByTenantIdQuery(tenantId, page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "Forbidden")
                return Forbid();
            return BadRequest(new { error = result.Error.Message });
        }
        return Ok(result.Value);
    }

    /// <summary>
    /// Get admins belonging to the current user's tenant
    /// Returns error if user is not associated with any tenant
    /// </summary>
    [HttpGet("myTenantAdmins")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMyTenantAdmins(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetMyTenantAdminsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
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

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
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

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create new admin (with optional explicit TenantId)
    /// </summary>
    [HttpPost]
    [PermissionRequired("admins.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAdmin([FromBody] CreateAdminRequest request)
    {
        // Decrypt tenantId if provided
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return BadRequest(new { error = "Invalid tenant ID" });
        }

        var command = new CreateAdminCommand(
            request.Username,
            request.Password,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Notes,
            request.RoleIds,
            request.UserGroupIds,
            tenantId,
            request.SendSetupEmail,
            request.MustChangePassword
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return CreatedAtAction(
            nameof(GetAdmin),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Create admin for the current user's tenant (gets TenantId from JWT token)
    /// If user is a system admin (no tenant), creates a system admin
    /// </summary>
    [HttpPost("createForMyTenant")]
    [PermissionRequired("admins.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateForMyTenant([FromBody] CreateAdminRequest request)
    {
        // Get current user's tenant from token
        var currentTenantId = _currentUser.TenantId;

        var command = new CreateAdminCommand(
            request.Username,
            request.Password,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Notes,
            request.RoleIds,
            request.UserGroupIds,
            currentTenantId, // Uses current user's tenant (null for system admins)
            request.SendSetupEmail,
            request.MustChangePassword
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return CreatedAtAction(
            nameof(GetAdmin),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update admin
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAdmin(string id, [FromBody] UpdateAdminRequest request)
    {
        var command = new UpdateAdminCommand(
            id,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Notes,
            request.IsActive
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete admin (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("admins.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAdmin(string id)
    {
        var command = new DeleteAdminCommand(id);
        var result = await _mediator.Send(command);

        if (result.IsSuccess)
            return NoContent();
        return result.Error.Type switch
        {
            Core.Application.Common.ErrorType.Forbidden => StatusCode(
                StatusCodes.Status403Forbidden,
                new { error = result.Error.Message }
            ),
            _ => NotFound(new { error = result.Error.Message }),
        };
    }

    /// <summary>
    /// Activate or deactivate admin
    /// </summary>
    [HttpPatch("{id}/active")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SetAdminActive(string id, [FromBody] bool isActive)
    {
        var command = new SetAdminActiveCommand(id, isActive);
        var result = await _mediator.Send(command);

        if (result.IsSuccess)
            return NoContent();
        return result.Error.Type switch
        {
            Core.Application.Common.ErrorType.Forbidden => StatusCode(
                StatusCodes.Status403Forbidden,
                new { error = result.Error.Message }
            ),
            _ => NotFound(new { error = result.Error.Message }),
        };
    }

    /// <summary>
    /// Change admin's own password
    /// </summary>
    [HttpPost("{id}/change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword(
        string id,
        [FromBody] ChangePasswordRequest request
    )
    {
        var command = new ChangeAdminPasswordCommand(
            id,
            request.CurrentPassword,
            request.NewPassword,
            request.TwoFactorCode
        );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Reset admin's password (by super admin)
    /// </summary>
    [HttpPost("{id}/reset-password")]
    [PermissionRequired("admins.reset_password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        string id,
        [FromBody] ResetPasswordRequest request
    )
    {
        var command = new ResetAdminPasswordCommand(id, request.NewPassword);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Assign role to admin
    /// </summary>
    [HttpPost("{id}/roles")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignRole(string id, [FromBody] AssignRoleRequest request)
    {
        var command = new AssignRoleToAdminCommand(
            id,
            request.RoleId,
            request.TenantId,
            request.InheritToChildren,
            request.ExpiresAt
        );

        var result = await _mediator.Send(command);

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
    /// Remove role from admin
    /// </summary>
    [HttpDelete("{id}/roles/{roleId}")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveRole(
        string id,
        string roleId,
        [FromQuery] string? tenantId = null
    )
    {
        var command = new RemoveRoleFromAdminCommand(id, roleId, tenantId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Sync all roles for an admin (Nuke &amp; Pave pattern).
    /// Replaces ALL existing roles with the provided list.
    /// </summary>
    [HttpPost("{id}/roles/sync")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SyncRoles(string id, [FromBody] SyncRolesRequest request)
    {
        var assignments = new List<RoleAssignmentDto>();
        foreach (var a in request.Assignments)
        {
            assignments.Add(new RoleAssignmentDto(a.RoleId, a.TenantId, a.InheritToChildren));
        }

        var result = await _mediator.Send(
            new SyncAdminRolesCommand(id, assignments, request.ScopeTenantId)
        );

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Forbidden => StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Activate selected admins
    /// </summary>
    [HttpPost("bulk/activate")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkUpdateAdminsStatusCommand(ids, true);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Deactivate selected admins
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkUpdateAdminsStatusCommand(ids, false);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete selected admins (Soft Delete)
    /// </summary>
    [HttpPost("bulk/delete")]
    [PermissionRequired("admins.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkDeleteAdminsCommand(Ids: ids);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Activate ALL matching admins
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll([FromBody] BulkAdminsFilterRequest filter)
    {
        var command = new BulkUpdateAdminsStatusCommand(null, true, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Deactivate ALL matching admins
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll([FromBody] BulkAdminsFilterRequest filter)
    {
        var command = new BulkUpdateAdminsStatusCommand(
            null,
            false,
            filter.Search,
            filter.IsActive
        );
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete ALL matching admins
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [PermissionRequired("admins.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> BulkDeleteAll([FromBody] BulkAdminsFilterRequest request)
    {
        var command = new BulkDeleteAdminsCommand(
            request.TenantId,
            request.Search,
            request.IsActive
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Impersonate an admin.
    /// DEPRECATED: Use POST /api/v1/auth/admin/impersonate/{id} instead.
    /// That endpoint is under the auth prefix where CookieAuthMiddleware sets httpOnly cookies.
    /// </summary>
    [HttpPost("{id}/impersonate")]
    [PermissionRequired("admins.impersonate")]
    [Obsolete("Use AdminAuthController.Impersonate which supports cookie-based auth")]
    public async Task<ActionResult<TokenResponse>> Impersonate(string id)
    {
        var command = new ImpersonateAdminCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Transfer admin to another tenant
    /// </summary>
    [HttpPost("{id}/transfer")]
    [PermissionRequired("admins.transfer")]
    public async Task<ActionResult> Transfer(string id, [FromBody] TransferAdminRequest request)
    {
        var command = new TransferAdminCommand(id, request.TargetTenantId, request.TargetRoleId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? Ok() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Transfer protection flag from the currently protected admin to another admin within the same tenant
    /// </summary>
    [HttpPost("transfer-protection")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TransferProtection(
        [FromBody] TransferProtectionRequest request
    )
    {
        var command = new TransferProtectionCommand(request.TargetAdminId);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Stream all admins matching the filter as Server-Sent Events (NDJSON).
    /// Uses AstraFlow v1.6.0 IStreamQuery — zero-buffer, connection-aware streaming.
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
        [FromQuery][ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? TenantId,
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
