using System.Security.Claims;
using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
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

    private async Task<IActionResult> SendResult<T>(
        IRequest<Result<T>> request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("context")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountContextDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetContext(CancellationToken ct) =>
        SendResult(new GetAccountContextQuery(), ct);

    [HttpGet("dossier")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountDossierDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetDossier(CancellationToken ct) =>
        SendResult(new GetAccountDossierQuery(), ct);

    [HttpPut("dossier")]
    [HttpPost("dossier/change-identity")]
    [ProducesResponseType(typeof(AccountDossierDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDossier(
        [FromBody] UpdateAccountDossierRequest request,
        CancellationToken ct
    )
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var command = new UpdateAccountDossierCommand(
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
            request.CustomFields,
            request.Email,
            request.Username
        )
        {
            RowVersion = request.RowVersion,
        };

        var updateResult = await _sender.Send(command, ct);
        if (updateResult.IsFailure)
            return this.ErrorResult(updateResult.Error);
        return await SendResult(new GetAccountDossierQuery(), ct);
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
        var result = await _sender.Send(
            new UpdateAdminAvatarCommand(id, stream, image.FileName),
            ct
        );
        return result.IsSuccess
            ? Ok(new { imageUrl = result.Value })
            : this.ErrorResult(result.Error);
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
    public Task<IActionResult> SendEmailVerification(CancellationToken ct) =>
        SendResult(
            new SendEmailVerificationCommand(
                User.FindFirst(ClaimTypes.Email)?.Value ?? "admin@scripe.org"
            ),
            ct
        );

    [HttpGet("dossier/export")]
    [HttpPost("dossier/export")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportAccountData(CancellationToken ct)
    {
        var dossier = await _sender.Send(new GetAccountDossierQuery(), ct);
        var governance = await _sender.Send(new GetAccountGovernanceQuery(), ct);
        var sessions = await _sender.Send(new GetAccountSessionsQuery(), ct);
        var activity = await _sender.Send(new GetAccountActivityQuery(null, null, 25), ct);
        var preferences = await _sender.Send(new GetAccountPreferencesQuery(), ct);
        return Ok(
            new
            {
                exportedAtUtc = DateTime.UtcNow,
                schemaVersion = "5.0",
                dossier = dossier.IsSuccess ? dossier.Value : null,
                governance = governance.IsSuccess ? governance.Value : null,
                sessions = sessions.IsSuccess ? sessions.Value : null,
                activity = activity.IsSuccess ? activity.Value : null,
                preferences = preferences.IsSuccess ? preferences.Value : null,
            }
        );
    }

    [HttpPost("dossier/deactivate")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateAccount(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();
        var dossier = await _sender.Send(new GetAccountDossierQuery(), ct);
        if (dossier.IsSuccess && dossier.Value.ClubMemberships.Any(m => m.IsPrimary))
        {
            return this.BadRequestError(
                "Sole Organization Owner Guardrail: Primary organization ownership must be transferred to another Super Admin before deactivating this executive account."
            );
        }

        await _sender.Send(
            new UpdateAccountDossierCommand(
                userId,
                null,
                null,
                null,
                IsAvailableForOperations: false
            ),
            ct
        );
        await _sender.Send(new RevokeAllSessionsCommand(userId, null), ct);
        return Ok(
            new
            {
                deactivated = true,
                message = "Account deactivated and all active sessions revoked.",
            }
        );
    }

    [HttpGet("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetSecurity(CancellationToken ct) =>
        SendResult(new GetAccountSecurityQuery(), ct);

    [HttpPut("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateSecurity(
        [FromBody] UpdateAccountSecurityRequest request,
        CancellationToken ct
    ) => SendResult(new UpdateAccountSecurityCommand(request), ct);

    [HttpGet("sessions")]
    [ProducesResponseType(typeof(AccountSessionsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetSessions(CancellationToken ct) =>
        SendResult(new GetAccountSessionsQuery(), ct);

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

    [HttpGet("activity")]
    [ProducesResponseType(typeof(AccountActivityDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetActivity(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default
    ) => SendResult(new GetAccountActivityQuery(search, category, pageSize), ct);

    [HttpGet("governance")]
    [ProducesResponseType(typeof(AccountGovernanceDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetGovernance(CancellationToken ct) =>
        SendResult(new GetAccountGovernanceQuery(), ct);

    [HttpPost("governance")]
    [HttpPost("governance/actions")]
    [ProducesResponseType(typeof(AccountDelegationItemDto), StatusCodes.Status200OK)]
    public Task<IActionResult> CreateGovernanceAction(
        [FromBody] CreateAccountGovernanceActionRequest request,
        CancellationToken ct
    ) => SendResult(new CreateAccountGovernanceActionCommand(request), ct);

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

    [HttpGet("plan")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetPlan(CancellationToken ct) =>
        SendResult(new GetAccountPlanQuery(), ct);

    [HttpPost("plan")]
    [HttpPost("plan/actions")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public Task<IActionResult> SubmitPlanAction(
        [FromBody] CreateAccountPlanActionRequest request,
        CancellationToken ct
    ) => SendResult(new CreateAccountPlanActionCommand(request), ct);

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetPreferences(CancellationToken ct) =>
        SendResult(new GetAccountPreferencesQuery(), ct);

    [HttpPut("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdatePreferences(
        [FromBody] UpdateAccountPreferencesRequest request,
        CancellationToken ct
    ) => SendResult(new UpdateAccountPreferencesCommand(request), ct);

    [HttpGet("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetNotifications(CancellationToken ct) =>
        SendResult(new GetAccountNotificationsQuery(), ct);

    [HttpPut("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateNotifications(
        [FromBody] UpdateAccountNotificationsRequest request,
        CancellationToken ct
    ) => SendResult(new UpdateAccountNotificationsCommand(request), ct);

    [HttpPost("notifications/test")]
    [ProducesResponseType(typeof(AccountNotificationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> SendTestNotification(
        [FromBody] SendTestAccountNotificationRequest? request,
        CancellationToken ct
    ) => SendResult(new SendTestAccountNotificationCommand(request?.Category ?? "Security"), ct);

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
            new Core.Application.Features.Notification.Commands.DeleteNotificationCommand(
                id,
                userId
            ),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpGet("integrations")]
    [ProducesResponseType(typeof(AccountIntegrationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetIntegrations(CancellationToken ct) =>
        SendResult(new GetAccountIntegrationsQuery(), ct);

    [HttpPost("integrations")]
    [ProducesResponseType(typeof(CreatedAccountIntegrationItemResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> CreateIntegrationItem(
        [FromBody] CreateAccountIntegrationItemRequest request,
        CancellationToken ct
    ) => SendResult(new CreateAccountIntegrationItemCommand(request), ct);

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
