using System.Security.Claims;
using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Clean 9-Page B2B Enterprise Account Console controller (/api/v1/account/*).
/// Self-service personal profile, security, sessions, audit activity, RBAC governance,
/// organization plan/quotas, workstation preferences, live notifications, and API/SSO integrations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account")]
[AdminOnly]
[BelongsToModule("Identity")]
[EnableRateLimiting("per-user")]
public sealed class AccountController : ControllerBase
{
    private readonly ISender _sender;
    private readonly ICurrentUser _currentUser;

    public AccountController(ISender sender, ICurrentUser currentUser)
    {
        _sender = sender;
        _currentUser = currentUser;
    }

    private bool TryGetAdminId(out Guid adminId)
    {
        if (_currentUser.Id is Guid cid && cid != Guid.Empty)
        {
            adminId = cid;
            return true;
        }
        var raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(raw, out adminId);
    }

    // ─── Context & Telemetry HUD ────────────────────────────────────────────

    [HttpGet("context")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountContextDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetContext(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountContextQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 1: Personal Profile & Dynamic Custom Fields (/account/dossier) ─

    [HttpGet("dossier")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountDossierDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDossier(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountDossierQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("dossier")]
    [ProducesResponseType(typeof(AccountDossierDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDossier(
        [FromBody] UpdateMyProfileRequest request,
        CancellationToken ct
    )
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var command = new UpdateMyProfileCommand(
            userId,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Bio,
            request.IsAvailableForOperations,
            request.StaffCode,
            request.ClubAffiliation,
            request.ActiveBranchName,
            request.AdminSettingsJson,
            request.CustomFields
        )
        {
            RowVersion = request.RowVersion,
        };

        var updateResult = await _sender.Send(command, ct);
        if (updateResult.IsFailure)
            return this.ErrorResult(updateResult.Error);

        var refreshed = await _sender.Send(new GetAccountDossierQuery(), ct);
        return refreshed.IsSuccess ? Ok(refreshed.Value) : this.ErrorResult(refreshed.Error);
    }

    [HttpPost("dossier/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadAvatar(IFormFile image, CancellationToken ct)
    {
        if (!TryGetAdminId(out var id))
            return Unauthorized();
        if (image == null || image.Length == 0)
            return this.BadRequestError("No image file provided");

        await using var stream = image.OpenReadStream();
        var result = await _sender.Send(new UpdateAdminAvatarCommand(id, stream, image.FileName), ct);
        return result.IsSuccess ? Ok(new { imageUrl = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpDelete("dossier/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        if (!TryGetAdminId(out var id))
            return Unauthorized();
        var result = await _sender.Send(new RemoveAdminAvatarCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("dossier/send-verification")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendEmailVerification(CancellationToken ct)
    {
        var email = User.FindFirst(ClaimTypes.Email)?.Value ?? "admin@scripe.org";
        var result = await _sender.Send(new SendEmailVerificationCommand(email), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 2: Security, 2FA & WebAuthn Passkeys (/account/security) ──────

    [HttpGet("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSecurity(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountSecurityQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSecurity(
        [FromBody] UpdateAccountSecurityRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new UpdateAccountSecurityCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 3: Active Workstations & Sessions (/account/sessions) ─────────

    [HttpGet("sessions")]
    [ProducesResponseType(typeof(AccountSessionsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountSessionsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("sessions/{sessionId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeSession(string sessionId, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var result = await _sender.Send(new RevokeSessionCommand(userId, sessionId), ct);
        return result.IsSuccess
            ? Ok(new { message = "Session revoked." })
            : this.ErrorResult(result.Error);
    }

    [HttpPost("sessions/revoke-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAllSessions(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var result = await _sender.Send(new RevokeAllSessionsCommand(userId, null), ct);
        return result.IsSuccess
            ? Ok(new { message = "All sessions revoked." })
            : this.ErrorResult(result.Error);
    }

    // ─── Page 4: Personal Security & Audit Log (/account/activity) ──────────

    [HttpGet("activity")]
    [ProducesResponseType(typeof(AccountActivityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActivity(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default
    )
    {
        var result = await _sender.Send(
            new GetAccountActivityQuery(search, category, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 5: Roles, Permissions & Access Scope (/account/governance) ────

    [HttpGet("governance")]
    [ProducesResponseType(typeof(AccountGovernanceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGovernance(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountGovernanceQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("governance")]
    [HttpPost("governance/actions")]
    [ProducesResponseType(typeof(AccountDelegationItemDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateGovernanceAction(
        [FromBody] CreateAccountGovernanceActionRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new CreateAccountGovernanceActionCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("governance/{delegationId}")]
    [HttpDelete("governance/delegations/{delegationId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeDelegation(string delegationId, CancellationToken ct)
    {
        var result = await _sender.Send(new RevokeAccountDelegationCommand(delegationId), ct);
        return result.IsSuccess
            ? Ok(new { message = "Authority delegation revoked." })
            : this.ErrorResult(result.Error);
    }

    // ─── Page 6: Organization Plan, Entitlements & Quotas (/account/plan) ───

    [HttpGet("plan")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlan(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountPlanQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("plan")]
    [HttpPost("plan/actions")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitPlanAction(
        [FromBody] CreateAccountPlanActionRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new CreateAccountPlanActionCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 7: Workstation, Theme & Regional Formatting (/account/preferences)

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPreferences(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountPreferencesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePreferences(
        [FromBody] UpdateAccountPreferencesRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new UpdateAccountPreferencesCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Page 8: Live Notification Preferences & Quiet Hours (/account/notifications)

    [HttpGet("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountNotificationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateNotifications(
        [FromBody] UpdateAccountNotificationsRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new UpdateAccountNotificationsCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("notifications/test")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendTestNotification(
        [FromBody] SendTestAccountNotificationRequest? request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(
            new SendTestAccountNotificationCommand(request?.Category ?? "Security"),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPatch("notifications/{id}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkNotificationAsRead(string id, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.MarkAsReadCommand(id, userId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPatch("notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllNotificationsAsRead(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.MarkAllAsReadCommand(userId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpDelete("notifications/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteNotificationItem(string id, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var result = await _sender.Send(
            new Core.Application.Features.Notification.Commands.DeleteNotificationCommand(id, userId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ─── Page 9: Connected SSO & Personal Access Tokens (/account/integrations)

    [HttpGet("integrations")]
    [ProducesResponseType(typeof(AccountIntegrationsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIntegrations(CancellationToken ct)
    {
        var result = await _sender.Send(new GetAccountIntegrationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("integrations")]
    [ProducesResponseType(typeof(CreatedAccountIntegrationItemResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateIntegrationItem(
        [FromBody] CreateAccountIntegrationItemRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(new CreateAccountIntegrationItemCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("integrations/{itemType}/{itemId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteIntegrationItem(
        string itemType,
        string itemId,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(
            new DeleteAccountIntegrationItemCommand(itemType, itemId),
            ct
        );
        return result.IsSuccess
            ? Ok(new { message = $"{itemType} item revoked." })
            : this.ErrorResult(result.Error);
    }
}
