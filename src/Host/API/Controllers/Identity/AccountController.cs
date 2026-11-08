// FILE-EXCEPTION: file length
using System.Security.Claims;
using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Sovereign Account World v3.0 self-service endpoints (/api/v1/account/*).
/// Replaces legacy /Admins/me endpoints and serves all 15 dedicated Sovereign Account slices.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account")]
[AdminOnly]
[BelongsToModule("Identity")]
[EnableRateLimiting("per-user")]
public class AccountController : ControllerBase
{
    private readonly ISender _mediator;

    public AccountController(ISender mediator)
    {
        _mediator = mediator;
    }

    private bool TryGetAdminId(out Guid adminId)
    {
        var raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(raw, out adminId);
    }

    /// <summary>Get consolidated Sovereign Account Context for the Telemetry HUD and Security Posture Ring.</summary>
    [HttpGet("context")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountContextResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetContext(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountContextQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get current administrator's Executive Dossier, Tactical Identity, and Multi-Club Memberships.</summary>
    [HttpGet("dossier")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AccountDossierResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDossier(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountDossierQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update current administrator's Executive Dossier and Tactical Identity.</summary>
    [HttpPut("dossier")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateDossier([FromBody] UpdateMyProfileRequest request, CancellationToken ct)
    {
        if (!TryGetAdminId(out var id)) return Unauthorized();

        var command = new UpdateMyProfileCommand(
            id,
            request.FirstName,
            request.LastName,
            request.PhoneNumber,
            request.Bio,
            request.IsAvailableForOperations,
            request.CoachingLicensesJson,
            request.TacticalPhilosophyJson,
            request.StaffCode,
            request.ClubAffiliation,
            request.ActiveBranchName,
            request.AdminSettingsJson
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Upload or replace current administrator's profile avatar.</summary>
    [HttpPost("dossier/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadAvatar(IFormFile image, CancellationToken ct)
    {
        if (!TryGetAdminId(out var id)) return Unauthorized();
        if (image == null || image.Length == 0) return this.BadRequestError("No image file provided");

        await using var stream = image.OpenReadStream();
        var result = await _mediator.Send(new UpdateAdminAvatarCommand(id, stream, image.FileName), ct);
        return result.IsSuccess ? Ok(new { imageUrl = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Remove current administrator's profile avatar.</summary>
    [HttpDelete("dossier/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        if (!TryGetAdminId(out var id)) return Unauthorized();
        var result = await _mediator.Send(new RemoveAdminAvatarCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Coaching Licenses, SafeSport Clearances, Digital Pass QR, and Approval Seal.</summary>
    [HttpGet("credentials")]
    [ProducesResponseType(typeof(AccountCredentialsSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCredentials(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountCredentialsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Add a credential or update Digital Approval Seal &amp; Signing PIN.</summary>
    [HttpPost("credentials")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertCredential([FromBody] UpsertAccountCredentialRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpsertAccountCredentialCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a coaching or safeguarding credential.</summary>
    [HttpDelete("credentials/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCredential(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new DeleteAccountCredentialCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Zero-Trust Security posture, Travel Shield, CIDR Policy, and Sudo state.</summary>
    [HttpGet("security")]
    [ProducesResponseType(typeof(AccountSecuritySliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSecurity(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountSecurityQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update Zero-Trust Security posture, Travel Shield, CIDR Policy, Duress PIN, or trigger Lockdown.</summary>
    [HttpPut("security")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateSecurity([FromBody] UpdateAccountSecuritySliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountSecurityCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Active Session Radar and SCRIPE Coach App QR pairing token.</summary>
    [HttpGet("sessions")]
    [ProducesResponseType(typeof(AccountSessionsSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountSessionsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke a specific workstation or mobile session.</summary>
    [HttpDelete("sessions/{tokenId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(string tokenId, CancellationToken ct)
    {
        if (!TryGetAdminId(out var id)) return Unauthorized();
        var result = await _mediator.Send(new RevokeSessionCommand(id, tokenId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke all remote sessions except the current workstation.</summary>
    [HttpDelete("sessions")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAllOtherSessions(CancellationToken ct)
    {
        if (!TryGetAdminId(out var id)) return Unauthorized();
        var result = await _mediator.Send(new RevokeAllSessionsCommand(id, null), ct);
        return result.IsSuccess ? Ok(new { revokedCount = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Get Field Hardware, Pitch-Side Tablets, and Wearable Telemetry Bridges.</summary>
    [HttpGet("devices")]
    [ProducesResponseType(typeof(AccountDevicesSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDevices(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountDevicesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Register a field hardware device or trigger an Offline Stadium Dead-Zone Sync.</summary>
    [HttpPost("devices")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertDevice([FromBody] UpsertAccountDeviceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpsertAccountDeviceCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke a field hardware device or wearable bridge.</summary>
    [HttpDelete("devices/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteDevice(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new DeleteAccountDeviceCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get PBAC Effective Permission Matrix, Provenance Lineage, and Delegations.</summary>
    [HttpGet("governance")]
    [ProducesResponseType(typeof(AccountGovernanceSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGovernance(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountGovernanceQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create an Acting-As delegation, update succession custody, or log Break-Glass elevation.</summary>
    [HttpPost("governance")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateGovernanceAction([FromBody] CreateAccountGovernanceActionRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateAccountGovernanceActionCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke an active Acting-As delegation.</summary>
    [HttpDelete("governance/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeDelegation(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new RevokeAccountDelegationCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get SOC2 Tamper-Evident Hash-Chained Audit Ledger.</summary>
    [HttpGet("activity")]
    [ProducesResponseType(typeof(AccountActivitySliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActivity([FromQuery] int count = 50, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAccountActivityQuery(Math.Clamp(count, 1, 100)), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Generate a time-boxed External FIFA/League Inspector Read-Only Audit Pass.</summary>
    [HttpPost("activity")]
    [ProducesResponseType(typeof(InspectorPassResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateInspectorPass([FromBody] CreateInspectorPassRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateInspectorPassCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get AES-256-GCM Personal Vault ciphertext and Data Sovereignty controls.</summary>
    [HttpGet("privacy")]
    [ProducesResponseType(typeof(AccountPrivacySliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrivacy(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountPrivacyQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update AES-256-GCM Personal Vault ciphertext and AI telemetry consent.</summary>
    [HttpPut("privacy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePrivacy([FromBody] UpdateAccountPrivacySliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountPrivacyCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Export signed GDPR / FIFA Data Portability Archive and Recovery Kit.</summary>
    [HttpPost("privacy")]
    [ProducesResponseType(typeof(PrivacyPortabilityExportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportPortabilityArchive(CancellationToken ct)
    {
        var result = await _mediator.Send(new ExportAccountPortabilityArchiveCommand(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get Workstation Ergonomics, Privacy Blur (Alt+P), and Hotkey Launchpad settings.</summary>
    [HttpGet("preferences")]
    [ProducesResponseType(typeof(AccountPreferencesSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPreferences(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountPreferencesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update Workstation Ergonomics, Privacy Blur (Alt+P), and Hotkey Launchpad settings.</summary>
    [HttpPut("preferences")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdateAccountPreferencesSliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountPreferencesCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Pitch-Side Sunlight Mode, Color-Blind Palette, and Regional Telemetry units.</summary>
    [HttpGet("accessibility")]
    [ProducesResponseType(typeof(AccountAccessibilitySliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAccessibility(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountAccessibilityQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update Pitch-Side Sunlight Mode, Color-Blind Palette, and Regional Telemetry units.</summary>
    [HttpPut("accessibility")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAccessibility([FromBody] UpdateAccountAccessibilitySliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountAccessibilityCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get SCRIPE AI Tactical Copilot Persona and Morning Briefing schedule.</summary>
    [HttpGet("ai-copilot")]
    [ProducesResponseType(typeof(AccountAiCopilotSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAiCopilot(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountAiCopilotQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update SCRIPE AI Tactical Copilot Persona and Morning Briefing schedule.</summary>
    [HttpPut("ai-copilot")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAiCopilot([FromBody] UpdateAccountAiCopilotSliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountAiCopilotCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Multi-Channel Alert Matrix and Match-Day Kickoff Focus Mode settings.</summary>
    [HttpGet("notifications")]
    [ProducesResponseType(typeof(AccountNotificationsSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountNotificationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update Multi-Channel Alert Matrix and Match-Day Kickoff Focus Mode settings.</summary>
    [HttpPut("notifications")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateNotifications([FromBody] UpdateAccountNotificationsSliceRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new UpdateAccountNotificationsCommand(request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Get Active Edition, Contract Countdown, 3-State Feature Matrix, and Quotas.</summary>
    [HttpGet("plan")]
    [ProducesResponseType(typeof(AccountPlanSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlan(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountPlanQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Submit a Role/Edition Upgrade Request or rotate the 6-digit Support Verification PIN.</summary>
    [HttpPost("plan")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreatePlanAction([FromBody] CreateAccountPlanActionRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateAccountPlanActionCommand(request), ct);
        return result.IsSuccess ? Ok(new { referenceOrPin = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Get B2B Executive Scouting Expense Vault and B2B2C Guardian Wallet.</summary>
    [HttpGet("billing")]
    [ProducesResponseType(typeof(AccountBillingSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBilling(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountBillingQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Submit a B2B Scouting/Travel Expense item or Guardian Wallet credit request.</summary>
    [HttpPost("billing")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateBillingItem([FromBody] CreateAccountBillingItemRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateAccountBillingItemCommand(request), ct);
        return result.IsSuccess ? Ok(new { receiptNumber = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>Get Personal Access Tokens, SSH/GPG Keys, CalDAV Feed, and HMAC Webhooks.</summary>
    [HttpGet("integrations")]
    [ProducesResponseType(typeof(AccountIntegrationsSliceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIntegrations(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAccountIntegrationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a SHA-256 Personal Access Token, SSH/GPG Key, HMAC Webhook, or rotate CalDAV token.</summary>
    [HttpPost("integrations")]
    [ProducesResponseType(typeof(CreateAccountIntegrationItemResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateIntegrationItem([FromBody] CreateAccountIntegrationItemRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateAccountIntegrationItemCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke or delete a PAT, SSH/GPG key, or Personal Webhook.</summary>
    [HttpDelete("integrations/{kind}/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteIntegrationItem(string kind, Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new DeleteAccountIntegrationItemCommand(kind, id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
