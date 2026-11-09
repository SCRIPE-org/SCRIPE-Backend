// FILE-EXCEPTION: file length
using System.Diagnostics;
using System.Linq;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for admin login command.
/// Generates a lean JWT token and primes the server-side permission cache.
///
/// MULTI-WORKSPACE FLOW:
///   Case A — Tenant-scoped login (tenantId provided in request):
///     Strict domain isolation. Only the admin belonging to that exact tenant is found.
///
///   Case A' — Platform admin explicit selection (IsPlatformAdmin = true):
///     User chose the Platform Administration workspace from the picker.
///     Lookup by identifier with TenantId = null → authenticates as platform admin.
///     Prevents the workspace picker infinite loop.
///
///   Case B — Platform login (no tenantId, not isPlatformAdmin):
///   Case B — Credentials-first discovery (no tenantId provided):
///     Finds all workspaces for the given identifier (email or username).
///     If multiple workspaces exist, validates password against all and returns
///     a workspace selection list for the user to choose from.
///     If only one exists, authenticates directly.
/// </summary>
public sealed class AdminLoginCommandHandler
    : IRequestHandler<AdminLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecurityOptions _securityOptions;
    private readonly IAuditService _auditService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ITenantPasswordValidator _tenantPasswordValidator;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ILogger<AdminLoginCommandHandler> _logger;
    private readonly IEmailSender _emailSender;
    private readonly IAccountSetupService _accountSetupService;

    public AdminLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IOptions<SecurityOptions> securityOptions,
        IAuditService auditService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ITenantPasswordValidator tenantPasswordValidator,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ILocalizer localizer,
        IMapper mapper,
        ILogger<AdminLoginCommandHandler> logger,
        IEmailSender emailSender,
        IAccountSetupService accountSetupService
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _securityOptions = securityOptions.Value;
        _auditService = auditService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _tenantPasswordValidator = tenantPasswordValidator;
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _l = localizer;
        _mapper = mapper;
        _logger = logger;
        _emailSender = emailSender;
        _accountSetupService = accountSetupService;
    }

    public async Task<Result<TokenResponse>> Handle(AdminLoginCommand request, CancellationToken ct)
    {
        var totalSw = Stopwatch.StartNew();
        var sw = new Stopwatch();

        Guid? requestedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            requestedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (requestedTenantId == Guid.Empty)
                requestedTenantId = null;
        }

        // ─── CASE A': Platform admin explicit selection ─────────────────────────────
        // User chose the Platform Administration workspace from the multi-workspace picker.
        // Authenticate directly against platform (TenantId = null), bypassing CASE B.
        // This prevents the workspace picker infinite loop caused by tenantId=null
        // being misinterpreted as a new discovery request.
        if (request.IsPlatformAdmin && !requestedTenantId.HasValue)
        {
            sw.Start();
            var platformAdmin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                null,
                ct
            );
            sw.Stop();

            if (platformAdmin == null)
            {
                await _auditService.LogLoginAttemptAsync(
                    request.Identifier,
                    false,
                    true,
                    "Platform admin not found when explicitly selected",
                    ct
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            return await AuthenticateSingleAdminAsync(
                platformAdmin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        // ─── CASE A: Tenant-scoped login (/login?_tenant=X or tenant subdomain) ───
        // Strict domain isolation: only match admin in that exact tenant.
        if (requestedTenantId.HasValue)
        {
            sw.Start();
            var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                requestedTenantId,
                ct
            );
            sw.Stop();

            if (admin == null)
            {
                await _auditService.LogLoginAttemptAsync(
                    request.Identifier,
                    false,
                    true,
                    "User not found or does not belong to this domain",
                    ct
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            return await AuthenticateSingleAdminAsync(
                admin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        // ─── CASE B: Platform login (no tenantId) ─────────────────────────────────
        //
        // Industry-standard credentials-first discovery:
        //   • Email   → cross-tenant discovery (may match platform + multiple tenants)
        //   • Username → platform admin lookup ONLY (usernames are tenant-unique by design)
        //
        // Password is validated against ALL matches. Only workspaces where the
        // password is correct are presented in the picker. This handles the real-world
        // case where a user changes their password in one tenant but not another.

        var isEmail = request.Identifier.Contains('@', StringComparison.Ordinal);

        if (!isEmail)
        {
            // ── CASE B-USERNAME: Platform-domain username lookup ──────────────────
            // Usernames cannot be discovered cross-tenant, so we only look up
            // the platform admin (TenantId = null). Tenant admins must use their
            // tenant domain (?_tenant=CODE) to log in with a username, or they
            // must use their email on the platform login page.
            sw.Start();
            var platformAdmin = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                null,
                ct
            );
            sw.Stop();

            if (platformAdmin == null)
            {
                await _auditService.LogLoginAttemptAsync(
                    request.Identifier,
                    false,
                    true,
                    "Platform admin not found by username — use email or log in via tenant domain",
                    ct
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            return await AuthenticateSingleAdminAsync(
                platformAdmin,
                request,
                sw.ElapsedMilliseconds,
                totalSw,
                ct
            );
        }

        // ── CASE B-EMAIL: Cross-tenant discovery ─────────────────────────────────
        // Load ALL admin records for this email across ALL tenants (platform + all tenants).
        // This includes admins where the password is wrong — the hybrid picker shows them
        // all, with different visual states based on IsPasswordVerified + IsLocked.
        sw.Start();
        // CRITICAL: Use the tracked version (no AsNoTracking) so that mutations below
        // (FailedLoginAttempts++, LockoutEnd) are persisted by SaveChangesAsync.
        // FindByEmailAcrossTenantsAsync uses AsNoTracking (read-only use only).
        var allAdmins = await _adminRepository.GetAllByEmailForLoginDiscoveryAsync(
            request.Identifier,
            ct
        );
        sw.Stop();

        if (allAdmins.Count == 0)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "No admin found for this email",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Validate password against ALL matches ────────────────────────────────
        // Each workspace is evaluated independently:
        //   • Locked admins   → IsLocked = true, LockedUntil = lockout expiry
        //   • Wrong password  → IsPasswordVerified = false (still shown, can unlock inline)
        //   • Right password  → IsPasswordVerified = true
        //   • Suspended/deactivated → IsDisabled = true (shown but non-clickable)
        // Failed attempts incremented only on wrong-password workspaces.
        // We always save lockout/attempt updates to prevent probing.

        var workspaceResults =
            new List<(AdminEntity Admin, bool PwdVerified, bool IsLocked, DateTime? LockedUntil)>();
        var anyChanges = false;
        var freshlyLockedOut = new List<AdminEntity>();

        foreach (var candidate in allAdmins)
        {
            // ── Lockout check ────────────────────────────────────────────────────
            if (candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow)
            {
                workspaceResults.Add(
                    (candidate, PwdVerified: false, IsLocked: true, candidate.LockoutEnd)
                );
                continue;
            }

            // ── Password check ───────────────────────────────────────────────────
            var pwdValid = candidate.VerifyPassword(request.Password, _passwordHasher.Verify);
            if (pwdValid)
            {
                candidate.ResetFailedAttempts();
                anyChanges = true;
                workspaceResults.Add((candidate, PwdVerified: true, IsLocked: false, null));
            }
            else
            {
                anyChanges = true;
                // Reaching this branch already implies the candidate was not locked a moment
                // ago (the guard above would have continue'd), so LockoutEnd transitioning to
                // a future value here is always a FRESH lockout — never a repeat of one already
                // in effect. Compared explicitly anyway so the alert trigger stays correct if
                // that guard is ever restructured.
                var wasLockedBefore =
                    candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow;
                candidate.RecordFailedAttempt(
                    _securityOptions.MaxFailedAttempts,
                    _securityOptions.LockoutMinutes
                );
                var isLockedAfter =
                    candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow;
                if (isLockedAfter)
                {
                    await _auditService.LogSecurityEventAsync(
                        AuditEventTypes.AccountLocked,
                        $"Admin '{request.Identifier}' locked after {candidate.FailedLoginAttempts} failed attempts (tenant: {candidate.TenantId?.ToString() ?? "platform"})",
                        ct
                    );
                    workspaceResults.Add(
                        (candidate, PwdVerified: false, IsLocked: true, candidate.LockoutEnd)
                    );

                    if (!wasLockedBefore)
                    {
                        freshlyLockedOut.Add(candidate);
                    }
                }
                else
                {
                    workspaceResults.Add((candidate, PwdVerified: false, IsLocked: false, null));
                }
            }
        }

        // Persist failed attempt / lockout changes
        if (anyChanges)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        // Alert AFTER the lockout is durable — one workspace can lock out independently of
        // the others matched by this email, so each gets its own alert.
        foreach (var admin in freshlyLockedOut)
        {
            await SendLockoutAlertAsync(admin, ct);
        }

        var passwordVerifiedAdmins = workspaceResults
            .Where(r => r.PwdVerified)
            .Select(r => r.Admin)
            .ToList();

        // ── No valid password match at all and all accounts are locked ───────────
        var allLocked2 = workspaceResults.All(r => r.IsLocked);
        if (allLocked2 && passwordVerifiedAdmins.Count == 0)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "All matching accounts are locked",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        // ── Security Check: If no password is verified for any workspace, return invalid credentials ──
        if (passwordVerifiedAdmins.Count == 0)
        {
            // If the user's account is pending first-time setup (unactivated),
            // they don't have an established password yet. If this email matches
            // a single unactivated account, trigger the auto-resend activation flow.
            if (allAdmins.Count == 1 && !allAdmins[0].IsAccountActivated)
            {
                return await AuthenticateSingleAdminAsync(
                    allAdmins[0],
                    request,
                    sw.ElapsedMilliseconds,
                    totalSw,
                    ct
                );
            }

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                false,
                "Invalid credentials - no password verified for any workspace",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Single password-verified workspace → authenticate directly ───────────
        if (
            passwordVerifiedAdmins.Count == 1
            && workspaceResults.All(r => r.PwdVerified || r.IsLocked)
        )
        {
            // All workspaces either match or are locked — if only 1 matches, go straight in
            var onlyMatch = workspaceResults.Where(r => r.PwdVerified).Select(r => r.Admin).First();
            // But only auto-login if there's only 1 workspace total, otherwise show picker
            if (workspaceResults.Count == 1)
            {
                return await AuthenticateSingleAdminAsync(
                    onlyMatch,
                    request,
                    sw.ElapsedMilliseconds,
                    totalSw,
                    ct
                );
            }
        }

        // ── Build workspace list for picker (all workspaces, mixed states) ───────
        var workspaces = workspaceResults
            .Select(r =>
            {
                var a = r.Admin;
                var isDisabled = false;
                string? disabledReason = null;

                // Suspended/cancelled tenant takes priority over other states
                if (a.Tenant?.IsSuspended == true)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.tenantSuspended"];
                }
                // GAP-M5: Also disable workspaces for administratively deactivated tenants
                else if (a.TenantId.HasValue && a.Tenant?.IsActive == false)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.tenantDeactivated"];
                }
                else if (!a.IsActive)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.accountDeactivated"];
                }

                return new WorkspaceChoiceDto(
                    TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                    TenantCode: a.Tenant?.Code ?? "",
                    TenantName: a.Tenant?.Name
                        ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                    LogoUrl: a.Tenant?.Settings?.LogoUrl,
                    IsPlatformAdmin: a.TenantId == null,
                    IsActivated: a.IsAccountActivated,
                    IsDisabled: isDisabled,
                    DisabledReason: disabledReason,
                    IsPasswordVerified: r.PwdVerified,
                    IsLocked: r.IsLocked,
                    LockedUntil: r.LockedUntil
                );
            })
            .ToList();

        _ = _auditService.LogLoginAttemptAsync(
            request.Identifier,
            false,
            false,
            $"Hybrid workspace picker — {workspaceResults.Count} total, {passwordVerifiedAdmins.Count} password-verified",
            ct
        );

        return new TokenResponse(
            AccessToken: null!,
            RefreshToken: null!,
            ExpiresAt: DateTime.MinValue,
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces
        );
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Shared authentication core — used by all 3 login paths.
    // Performs all security checks and issues JWT tokens.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task<Result<TokenResponse>> AuthenticateSingleAdminAsync(
        AdminEntity admin,
        AdminLoginCommand request,
        long dbQueryMs,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        var sw = new Stopwatch();

        // Check if tenant is suspended/canceled FIRST (before IsActive check).
        // Suspension deactivates all admins, so we want users to see the real reason
        // instead of a generic "account deactivated" message.
        if (admin.Tenant != null && admin.Tenant.IsSuspended)
        {
            var isCanceled = admin.Tenant.SuspensionType == "Canceled";
            var reason = admin.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Tenant is {admin.Tenant.SuspensionType}: {reason}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        // GAP-M5 FIX: Also block login when the tenant is administratively deactivated (IsActive = false).
        // This is distinct from IsSuspended (payment-driven) — IsActive is a manual admin toggle.
        if (admin.TenantId.HasValue && admin.Tenant != null && !admin.Tenant.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Tenant is deactivated (IsActive = false)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account not yet activated - triggering setup resend check",
                ct
            );
            var resendResult = await _accountSetupService.ResendSetupEmailAsync(admin, ct);
            return Error.Unauthorized(ErrorCodes.AccountNotActivated, resendResult.Message);
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Account locked until {admin.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        // Verify password
        sw.Start();
        var isPasswordValid = admin.VerifyPassword(request.Password, _passwordHasher.Verify);
        sw.Stop();
        var pwdHashMs = sw.ElapsedMilliseconds;

        if (!isPasswordValid)
        {
            // Same before/after LockoutEnd comparison as the cross-tenant discovery loop:
            // this call site is also only reached when the admin was not already locked
            // (the check above returns early otherwise), so wasLockedBefore is always false
            // in practice — kept explicit rather than assumed.
            var wasLockedBefore = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
            admin.RecordFailedAttempt(
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes
            );
            var wasLocked = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
            if (wasLocked)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"Admin '{request.Identifier}' locked after {admin.FailedLoginAttempts} failed attempts",
                    ct
                );
            }
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                wasLocked ? "Account locked" : "Invalid password",
                ct
            );

            if (wasLocked && !wasLockedBefore)
            {
                await SendLockoutAlertAsync(admin, ct);
            }

            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Password expiry check ────────────────────────────────────────────────
        // Platform admins (TenantId = null) are exempt — they use system-level
        // password policies configured elsewhere. Expiry only applies to tenant admins.
        if (admin.TenantId.HasValue)
        {
            var isExpired = await _tenantPasswordValidator.IsPasswordExpiredAsync(
                admin.PasswordLastChanged,
                admin.TenantId,
                ct
            );
            if (isExpired && !admin.MustChangePassword)
            {
                // Mark expired so downstream consumers see it — no need for a separate code path;
                // the existing MustChangePassword flow handles the redirect to /change-password.
                admin.MustChangePassword = true;
                await _unitOfWork.SaveChangesAsync(ct);
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.PasswordChanged,
                    $"Password expired for admin '{request.Identifier}' — forcing change",
                    ct
                );
            }
        }

        // Check if 2FA is enabled — return challenge instead of tokens
        if (admin.IsTwoFactorEnabled)
        {
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        // Load admin with full role/permission graph for token generation
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime the server-side permission cache
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        sw.Restart();
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        sw.Stop();
        var tokenGenMs = sw.ElapsedMilliseconds;

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.StaySignedIn
                ? DateTime.UtcNow.AddDays(7)
                : DateTime.UtcNow.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        admin.LastLoginAt = DateTime.UtcNow;
        admin.ResetFailedAttempts();

        await _unitOfWork.SaveChangesAsync(ct);

        // Fire-and-forget: don't block login response for audit write.
        // Use a continuation to capture any exceptions rather than silently discarding them.
        _ = _auditService
            .LogLoginAttemptAsync(request.Identifier, true, true, null, CancellationToken.None)
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for login: {Identifier}",
                        request.Identifier
                    ),
                TaskContinuationOptions.OnlyOnFaulted
            );

        // Enrich login response with subscription status for tenant admins
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        // ── Compute default post-login redirect path ───────────────────────────
        // Super admins and platform admins (no TenantId) always go to the main dashboard.
        // Tenant admins go to /hub ONLY if they have NO access to any Admin-type workspace
        // (i.e., all their workspaces are module workspaces like CRM, HRMS).
        var defaultRedirectPath = "/";
        if (admin.TenantId.HasValue && !tokenData.IsSystemProtectedAdmin)
        {
            var allWorkspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
            var adminTypeWorkspaces = allWorkspaces
                .Where(w => w.Type == WorkspaceType.Admin)
                .ToList();

            if (adminTypeWorkspaces.Count > 0)
            {
                var adminPermissions = tokenData.Permissions.ToHashSet(
                    StringComparer.OrdinalIgnoreCase
                );
                var roleIds = adminWithRoles.AdminRoles.Select(r => r.RoleId).ToList();
                var roleMenuItems =
                    roleIds.Count > 0
                        ? await _roleMenuItemRepository.GetByRoleIdsAsync(roleIds, ct)
                        : [];
                var explicitlyVisible = roleMenuItems
                    .Where(rm => rm.IsVisible)
                    .Select(rm => rm.MenuItemId)
                    .ToHashSet();
                var explicitlyHidden = roleMenuItems
                    .Where(rm => !rm.IsVisible)
                    .Select(rm => rm.MenuItemId)
                    .ToHashSet();
                explicitlyHidden.ExceptWith(explicitlyVisible);

                var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);
                var hasAdminWorkspaceAccess = adminTypeWorkspaces.Any(ws =>
                {
                    var wsItems = allMenuItems.Where(m =>
                        m.WorkspaceId == ws.Id || m.WorkspaceId is null
                    );
                    return wsItems.Any(m =>
                    {
                        if (explicitlyHidden.Contains(m.Id))
                            return false;
                        if (explicitlyVisible.Contains(m.Id))
                            return true;
                        if (
                            !string.IsNullOrEmpty(m.Resource)
                            && !adminPermissions.Contains($"{m.Resource}.view")
                        )
                            return false;
                        return true;
                    });
                });

                if (!hasAdminWorkspaceAccess)
                    defaultRedirectPath = "/hub";
            }
        }

        totalSw.Stop();
        if (totalSw.ElapsedMilliseconds > 2000)
        {
            _logger.LogWarning(
                "Admin login took abnormally long: {TotalMs}ms (DB: {DbMs}ms, Pwd: {PwdMs}ms, Token: {TokenMs}ms) for identifier {Identifier}",
                totalSw.ElapsedMilliseconds,
                dbQueryMs,
                pwdHashMs,
                tokenGenMs,
                request.Identifier
            );
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            StaySignedIn: request.StaySignedIn,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile,
            DefaultRedirectPath: defaultRedirectPath
        );
    }

    // ─────────────────────────────────────────────────────────────────────────
    // EmailSenderRole.Auth documents "account lockout alerts" as part of its role —
    // this is that alert. Best-effort: a failed send must never fail the login
    // response the caller is waiting on, so errors are caught and logged, not thrown.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task SendLockoutAlertAsync(AdminEntity admin, CancellationToken ct)
    {
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    admin.Email,
                    "SecurityAlert",
                    new Dictionary<string, string>
                    {
                        { "UserName", admin.FirstName ?? admin.Username },
                        {
                            "AlertReason",
                            $"Your account was temporarily locked after several failed sign-in attempts. "
                                + $"It will unlock automatically in {_securityOptions.LockoutMinutes} minutes, at {admin.LockoutEnd:f} UTC."
                        },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send lockout security alert email for admin {AdminId}",
                admin.Id
            );
        }
    }
}
