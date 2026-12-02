using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="AdminsController"/> covering CRUD operations, password resets, and 2FA security actions.
/// </summary>
public sealed partial class AdminsController
{
    /// <summary>
    /// Create new admin (with optional explicit TenantId)
    /// </summary>
    [HttpPost]
    [PermissionRequired("admins.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAdmin([FromBody] CreateAdminRequest request)
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return this.BadRequestError("Invalid tenant ID");
        }

        var command = new CreateAdminCommand(
            request.Username,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Notes,
            request.RoleIds,
            request.UserGroupIds,
            tenantId
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetAdmin),
            id => new { id },
            id => new { id }
        );
    }

    /// <summary>
    /// Create admin for the current user's tenant (gets TenantId from JWT token)
    /// If user is a system admin (no tenant), creates a system admin
    /// </summary>
    [HttpPost("current-tenant")]
    [PermissionRequired("admins.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCurrentTenantAdmin([FromBody] CreateAdminRequest request)
    {
        var currentTenantId = _currentUser.TenantId;

        var command = new CreateAdminCommand(
            request.Username,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Email,
            request.Notes,
            request.RoleIds,
            request.UserGroupIds,
            currentTenantId
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetAdmin),
            id => new { id },
            id => new { id }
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
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Change admin's own password and rotate the active session tokens in-place.
    /// </summary>
    [HttpPost("{id}/change-password")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword(
        string id,
        [FromBody] ChangePasswordRequest request
    )
    {
        var refreshCookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        var refreshToken = !string.IsNullOrWhiteSpace(request.RefreshToken)
            ? request.RefreshToken
            : Request?.Headers["X-Refresh-Token"].FirstOrDefault()
                ?? Request?.Cookies[refreshCookieName]
                ?? Request?.Cookies["scr_refresh_token"];

        var command = new ChangeAdminPasswordCommand(
            id,
            request.CurrentPassword,
            request.NewPassword,
            request.TwoFactorCode,
            refreshToken,
            Request?.Headers.UserAgent.ToString(),
            HttpContext?.Connection.RemoteIpAddress?.ToString()
        );
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Send a single-use password reset email link to an active administrator and revoke their active sessions.
    /// </summary>
    [HttpPost("{id}/reset-password")]
    [PermissionRequired("admins.reset_password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetPassword(
        string id,
        [FromBody(
            EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow
        )]
            ResetPasswordRequest? request = null
    )
    {
        var command = new ResetAdminPasswordCommand(id, request?.Reason);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Reset an administrator's MFA factors (TOTP and optionally passkeys), require re-enrollment on next login, and revoke active sessions.
    /// </summary>
    [HttpPost("{id}/reset-mfa")]
    [PermissionRequired("admins.update")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetMfa(
        string id,
        [FromBody(
            EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow
        )]
            ResetAdminMfaRequest? request = null
    )
    {
        var command = new ResetAdminMfaCommand(
            id,
            request?.Reason,
            request?.RevokePasskeys ?? false
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
