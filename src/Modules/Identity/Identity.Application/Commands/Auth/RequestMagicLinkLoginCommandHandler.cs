using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Generates ONE cryptographically random magic-link token, stores its SHA256 hash on
/// ALL admin records that share the email (multi-workspace support), and sends a single email.
///
/// Security invariants (security-policy.md §3):
///   - Enumeration-safe: always returns success whether or not the email exists, whether the
///     supplied tenant identifier is valid, and whether the email was actually sent.
///   - Token = 32 bytes from RandomNumberGenerator → URL-safe base64 (43 chars).
///   - Only the SHA256 hash is stored — raw token is NEVER persisted.
///   - A new request invalidates any previous pending token on ALL admin records for this email.
///   - ONE email sent regardless of how many workspaces the email belongs to.
///   - Per-account resend cooldown (<see cref="ResendCooldown"/>): a request arriving while a
///     link younger than the cooldown is still pending is acknowledged but NOT re-sent, so the
///     endpoint cannot be used to mail-bomb a mailbox (in addition to the "Login" IP rate limit).
///   - If a tenantId is provided (tenant-scoped login page), only that specific admin receives the link.
///     The tenantId is an encrypted identifier decoded via <see cref="IIdEncryptionService.TryDecrypt"/>;
///     an undecodable non-empty value is treated as "no such account" (silent success).
///
/// Link URL (tenant-aware):
///   - Exactly one eligible workspace and it belongs to a tenant → tenant-scoped URL
///     (<see cref="ITenantUrlResolver.GetTenantUrlAsync"/>: tenant domain / subdomain / dev <c>?_tenant=</c>),
///     so tenant users never land on the platform host.
///   - Exactly one eligible workspace and it is a platform admin → platform URL
///     (<see cref="ITenantUrlResolver.GetPlatformUrl"/>).
///   - Several eligible workspaces (platform login page, shared email) → platform URL; the
///     verify step shows the workspace picker.
///
/// Multi-workspace flow (platform login page):
///   1. User enters email → one magic link email is sent.
///   2. User clicks link → VerifyMagicLinkLoginCommandHandler resolves the token.
///      - If multiple active admins share the token hash → returns RequiresWorkspaceSelection.
///      - If only one admin has the token → issues JWT directly.
///   3. Frontend redirects to workspace picker if needed.
/// </summary>
public sealed class RequestMagicLinkLoginCommandHandler
    : IRequestHandler<RequestMagicLinkLoginCommand, Result<MagicLinkRequestResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantUrlResolver _tenantUrlResolver;
    private readonly ILogger<RequestMagicLinkLoginCommandHandler> _logger;

    /// <summary>Lifetime of an issued magic link.</summary>
    public static readonly TimeSpan TokenTtl = TimeSpan.FromMinutes(10);

    /// <summary>Minimum time between two magic-link emails for the same account(s).</summary>
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestMagicLinkLoginCommandHandler"/> class.
    /// </summary>
    public RequestMagicLinkLoginCommandHandler(
        IAdminRepository adminRepository,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ITenantUrlResolver tenantUrlResolver,
        ILogger<RequestMagicLinkLoginCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _tenantUrlResolver = tenantUrlResolver;
        _logger = logger;
    }

    /// <summary>
    /// Handles the request magic link login operation.
    /// </summary>
    public async Task<Result<MagicLinkRequestResult>> Handle(
        RequestMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        // ── Resolve tenantId if provided (tenant-scoped login page) ──────────────
        // Empty/null = platform login page (cross-workspace discovery). A non-empty value that
        // cannot be decrypted is NOT silently widened to the platform scope: it matches nothing.
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null)
                return new MagicLinkRequestResult(Sent: true); // enumeration-safe no-op

            if (tenantId == Guid.Empty)
                tenantId = null;
        }

        // ── Discover admin(s) for this email ─────────────────────────────────────
        // If tenantId is set (tenant-scoped login), scope to that tenant only.
        // On the platform login page (tenantId = null), discover ALL admin accounts
        // for this email so all workspaces get the same magic-link token.
        IReadOnlyList<AdminEntity> admins;

        if (tenantId.HasValue)
        {
            // Tenant-scoped: find only that specific admin.
            // Must use IgnoreQueryFilters path because the global tenant filter collapses to
            // "WHERE TenantId IS NULL" on anonymous requests (CurrentTenantId = null), which
            // silently excludes all tenant admins (TenantId != null).
            var single = await _adminRepository.GetByEmailForPasswordResetAsync(
                normalizedEmail,
                tenantId,
                ct
            );
            admins = single is null ? [] : [single];
        }
        else
        {
            // Platform login: find all admin records for this email across all tenants
            admins = await _adminRepository.FindByEmailAcrossTenantsAsync(normalizedEmail, ct);
        }

        // Filter to only active, activated accounts of active, non-suspended tenants — others are
        // silently skipped (enumeration-safe; verify re-checks everything anyway).
        var activeAdmins = admins
            .Where(a =>
                a.IsActive
                && a.IsAccountActivated
                && (a.Tenant is null || (a.Tenant.IsActive && !a.Tenant.IsSuspended))
            )
            .ToList();

        if (activeAdmins.Count == 0)
        {
            // Enumeration-safe: return success even if no account found
            return new MagicLinkRequestResult(Sent: true);
        }

        // ── Resend cooldown (mail-bomb protection) ───────────────────────────────
        // The pending token's expiry minus TTL is its issue time, so no extra storage is needed.
        var now = DateTime.UtcNow;
        if (
            activeAdmins.All(a =>
                a.MagicLinkTokenExpiry is { } pendingExpiry
                && pendingExpiry - TokenTtl > now - ResendCooldown
            )
        )
        {
            _logger.LogInformation("Magic-link request suppressed by resend cooldown");
            return new MagicLinkRequestResult(Sent: true);
        }

        // ── Generate ONE token for ALL workspaces ────────────────────────────────
        // A single raw token is generated. Its SHA256 hash is stored on every admin
        // record for this email. When the link is clicked:
        //   - GetAllByMagicLinkTokenHashAsync finds which admin(s) have this hash.
        //   - If multi-workspace: return workspace picker.
        //   - If single workspace: issue JWT directly.
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert
            .ToBase64String(rawBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        var expiry = now.Add(TokenTtl);

        // Store hash on all active admin records via direct SQL UPDATE.
        // FindByEmailAcrossTenantsAsync returns AsNoTracking entities — any property
        // changes on those objects are invisible to EF's change tracker, so SaveChanges
        // would silently write nothing. ExecuteUpdateAsync bypasses tracking entirely
        // (and is committed immediately — no unit-of-work flush is required).
        var adminIds = activeAdmins.Select(a => a.Id).ToList();
        await _adminRepository.UpdateMagicLinkTokenAsync(adminIds, hash, expiry, ct);

        // ── Send ONE email (same link works for all workspaces) ──────────────────
        // The email uses the first active admin's display name for personalization.
        var displayAdmin = activeAdmins[0];
        var workspaceCount = activeAdmins.Count;
        var magicLinkUrl = await BuildMagicLinkUrlAsync(activeAdmins, rawToken, ct);

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    normalizedEmail,
                    "MagicLinkLogin",
                    new Dictionary<string, string>
                    {
                        { "Token", rawToken },
                        { "MagicLinkUrl", magicLinkUrl },
                        { "UserName", displayAdmin.FirstName ?? displayAdmin.Username },
                        { "ExpiryMinutes", TokenTtl.TotalMinutes.ToString("0") },
                        // Passed so email template can say "Sign in to your N workspace(s)" if multi
                        { "WorkspaceCount", workspaceCount.ToString() },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send magic-link email");
        }

        _logger.LogInformation(
            "Magic-link token issued across {WorkspaceCount} workspace(s)",
            workspaceCount
        );

        return new MagicLinkRequestResult(Sent: true);
    }

    /// <summary>
    /// Builds the link target: tenant-scoped for a single tenant workspace, platform otherwise.
    /// </summary>
    private async Task<string> BuildMagicLinkUrlAsync(
        IReadOnlyList<AdminEntity> eligibleAdmins,
        string rawToken,
        CancellationToken ct
    )
    {
        var path = $"magic-link?token={rawToken}";

        if (eligibleAdmins.Count == 1)
        {
            var only = eligibleAdmins[0];
            var tenantCode = only.Tenant?.Code;
            if (only.TenantId is { } tid && !string.IsNullOrWhiteSpace(tenantCode))
                return await _tenantUrlResolver.GetTenantUrlAsync(tid, tenantCode, path, ct);
        }

        return _tenantUrlResolver.GetPlatformUrl(path);
    }
}
