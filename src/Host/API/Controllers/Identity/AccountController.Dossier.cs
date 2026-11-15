using System.Security.Claims;
using API.Extensions;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Account context, dossier, and account deactivation endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Retrieves the current administrator's B2B profile dossier, club memberships, and custom fields.
    /// </summary>
    [HttpGet("dossier")]
    [ProducesResponseType(typeof(AccountDossierDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetDossier(CancellationToken ct) =>
        SendResult(new GetAccountDossierQuery(), ct);

    /// <summary>
    /// Updates the current administrator's B2B dossier fields with optimistic concurrency protection.
    /// </summary>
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

        return this.ToIdempotentOkResult(await _sender.Send(command, ct));
    }

    /// <summary>
    /// Uploads or replaces the current administrator's profile avatar image.
    /// </summary>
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
        return this.ToIdempotentOkResult(result, value => new { imageUrl = value });
    }

    /// <summary>
    /// Removes the current administrator's profile avatar image.
    /// </summary>
    [HttpDelete("dossier/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        if (!TryGetAdminId(out var id))
            return Unauthorized();

        var result = await _sender.Send(new RemoveAdminAvatarCommand(id), ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }

    /// <summary>
    /// Sends an email verification message to the current administrator's email address.
    /// </summary>
    [HttpPost("dossier/send-verification")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> SendEmailVerification(CancellationToken ct) =>
        SendIdempotentResult(
            new SendEmailVerificationCommand(
                User.FindFirst(ClaimTypes.Email)?.Value ?? "admin@scripe.org"
            ),
            ct
        );

    /// <summary>
    /// Exports personal dossier, governance, sessions, activity, and preferences snapshots as JSON.
    /// </summary>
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

    /// <summary>
    /// Marks the administrator account unavailable for operations and revokes all active sessions.
    /// </summary>
    [HttpPost("dossier/deactivate")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateAccount(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var dossier = await _sender.Send(new GetAccountDossierQuery(), ct);
        if (dossier.IsFailure)
            return this.ErrorResult(dossier.Error);

        if (dossier.Value.ClubMemberships.Any(static m => m.IsPrimary))
        {
            return this.BadRequestError(
                "Sole Organization Owner Guardrail: Primary organization ownership must be transferred to another Super Admin before deactivating this executive account."
            );
        }

        var updateResult = await _sender.Send(
            new UpdateAccountDossierCommand(
                userId,
                null,
                null,
                null,
                IsAvailableForOperations: false
            )
            {
                RowVersion = dossier.Value.RowVersion,
            },
            ct
        );
        if (updateResult.IsFailure)
            return this.ErrorResult(updateResult.Error);

        var revokeResult = await _sender.Send(new RevokeAllSessionsCommand(userId, null), ct);
        if (revokeResult.IsFailure)
            return this.ErrorResult(revokeResult.Error);

        return this.ToIdempotentOkResult(
            updateResult,
            new
            {
                deactivated = true,
                message = "Account deactivated and all active sessions revoked.",
            }
        );
    }
}
