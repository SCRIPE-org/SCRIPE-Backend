// FILE-EXCEPTION: file length
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handler for RegisterTenantSelfServiceCommand.
///
/// Orchestrates self-service signup registration (Identity-only transaction):
///   1. Validate email verification token (HMAC-signed, 15-min TTL)
///   2. Validate subdomain (format + reserved + uniqueness)
///   3. Hash password (Argon2id)
///   4. Create Tenant + TenantSettings (eager — GAP-C3)
///   5. Create Super Admin role (0 permissions — populated by edition bridge)
///   6. Create Default role (0 permissions)
///   7. Create Admin (owner) with activated account
///   8a. FREE edition  → issue JWT immediately; Mode = "active"
///   8b. TRIAL/PAID    → create SignupSession (AwaitingPayment); Mode = "checkout"
///       Host controller dispatches AssignEditionSelfServiceCommand (Entitlements)
///       which creates the Stripe Checkout session and updates SignupSession.
///
/// Clean Architecture note: this handler lives in Identity.Application and CANNOT
/// reference Entitlements types. The "checkout" path returns TenantId and EditionId
/// so the Host controller can dispatch AssignEditionSelfServiceCommand cross-module.
///
/// GAP-M1 FIX: Removed GetAllAsync permission grant — permissions come from edition features.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandHandler
    : IRequestHandler<RegisterTenantSelfServiceCommand, Result<SelfServiceSignupResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ISignupSessionRepository _signupSessionRepository;
    private readonly IJwtService _jwtService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;
    private readonly ILogger<RegisterTenantSelfServiceCommandHandler> _logger;
    private readonly TenancySettings _tenancySettings;

    public RegisterTenantSelfServiceCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ISignupSessionRepository signupSessionRepository,
        IJwtService jwtService,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        IAuditService auditService,
        IConfiguration configuration,
        ILocalizer localizer,
        IMapper mapper,
        ILogger<RegisterTenantSelfServiceCommandHandler> logger,
        IOptions<TenancySettings> tenancySettings
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _signupSessionRepository = signupSessionRepository;
        _jwtService = jwtService;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _emailSender = emailSender;
        _auditService = auditService;
        _configuration = configuration;
        _l = localizer;
        _mapper = mapper;
        _logger = logger;
        _tenancySettings = tenancySettings.Value;
    }

    public async Task<Result<SelfServiceSignupResult>> Handle(
        RegisterTenantSelfServiceCommand request,
        CancellationToken ct
    )
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var subdomain = request.Subdomain.Trim().ToLowerInvariant();

        // ═══════════════════════════════════════════════════════════════════
        // Step 1: Validate email verification token
        // ═══════════════════════════════════════════════════════════════════
        var jwtSecret = _configuration["Jwt:Secret"];
        if (string.IsNullOrEmpty(jwtSecret))
        {
            return Error.Problem("jwt_not_configured", "Jwt:Secret not configured");
        }

        if (
            !VerifySignupOtpCommandHandler.ValidateVerificationToken(
                request.EmailVerificationToken,
                email,
                jwtSecret
            )
        )
        {
            _logger.LogWarning(
                "Self-service signup: invalid/expired verification token for email hash {EmailHash}",
                email.GetHashCode()
            );
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Email verification token is invalid or expired. Please verify your email again."
            );
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 2: Validate subdomain (format + reserved + uniqueness)
        // ═══════════════════════════════════════════════════════════════════
        if (await _tenantRepository.CodeExistsAsync(subdomain.ToUpperInvariant(), null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 3: Hash password (Argon2id)
        // ═══════════════════════════════════════════════════════════════════
        var passwordHash = _passwordHasher.Hash(request.Password);

        // ═══════════════════════════════════════════════════════════════════
        // Step 4: Parse full name
        // ═══════════════════════════════════════════════════════════════════
        var nameParts = request
            .FullName.Trim()
            .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = nameParts.Length > 0 ? nameParts[0] : "Admin";
        var lastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;

        // ═══════════════════════════════════════════════════════════════════
        // Step 5–13: Create all entities in a transaction
        // ═══════════════════════════════════════════════════════════════════
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var superAdminRoleId = Guid.NewGuid();
        var defaultRoleId = Guid.NewGuid();
        var tenantCode = subdomain.ToUpperInvariant();
        AdminEntity superAdminUser = null!;

        // Narrow TOCTOU window: the CodeExistsAsync check in Step 2 above and the INSERT
        // below are not atomic, so two concurrent requests for the same subdomain can both
        // pass the check and then race the insert. Tenant.Code carries a real DB-level unique
        // index (see TenantConfiguration) that is the actual guard against a collision; the
        // catch below only turns that DB-level violation into a friendly conflict response
        // instead of letting it surface as an unhandled 500.
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async (cancellationToken) =>
                {
                    // ── Create Tenant ──
                    var tenant = new Identity.Domain.Entities.Tenant
                    {
                        Id = tenantId,
                        Name = request.WorkspaceName.Trim(),
                        Code = tenantCode,
                        IsActive = true,
                        HierarchyLevel = 0,
                        HierarchyPath = "/",
                    };

                    await _tenantRepository.AddAsync(tenant, cancellationToken);

                    // ── Create TenantDomain (auto-generated subdomain) ──
                    var platformDomain = _tenancySettings.PlatformDomain;
                    var autoDomain = new Identity.Domain.Entities.TenantDomain
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        Domain = $"{subdomain}.{platformDomain}",
                        Type = "auto",
                        IsPrimary = true,
                        IsVerified = true,
                        VerifiedAt = DateTime.UtcNow,
                    };
                    tenant.Domains.Add(autoDomain);

                    // GAP-C3 FIX: Create TenantSettings eagerly — prevents NRE on tenant.Settings.X access.
                    var tenantSettings = new TenantSettings
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                    };
                    tenant.Settings = tenantSettings;

                    // GAP-M1 FIX: Removed GetAllAsync — no longer dumping ALL permissions onto the tenant.
                    // Permissions come exclusively from the edition's features via the SubscriptionChangedEvent bridge.

                    // ── Create Super Admin Role (0 permissions — populated by edition bridge) ──
                    var superAdminRole = new Identity.Domain.Entities.Role
                    {
                        Id = superAdminRoleId,
                        Code = $"{tenantCode}_SUPER_ADMIN",
                        NameEn = $"{request.WorkspaceName.Trim()} Super Admin",
                        NameAr = $"مدير {request.WorkspaceName.Trim()} الأعلى",
                        TenantId = tenantId,
                        Priority = 1,
                        IsSystem = true,
                        IsDeletable = false,
                        IsActive = true,
                        IsTenantSuperAdmin = true,
                        IsPermissionLocked = false, // UNLOCKED so permission inserts work after bridge sync
                    };

                    await _roleRepository.AddAsync(superAdminRole, cancellationToken);

                    // ── Create Default Role (no permissions) ──
                    var defaultRole = new Identity.Domain.Entities.Role
                    {
                        Id = defaultRoleId,
                        Code = $"{tenantCode}_DEFAULT",
                        NameEn = $"{request.WorkspaceName.Trim()} Default",
                        NameAr = $"الافتراضي لـ {request.WorkspaceName.Trim()}",
                        TenantId = tenantId,
                        Priority = 999,
                        IsSystem = true,
                        IsDeletable = false,
                        IsActive = true,
                        IsDefaultRole = true,
                    };

                    await _roleRepository.AddAsync(defaultRole, cancellationToken);

                    // ── Create Admin (owner) — account is pre-activated ──
                    var requestUsername = request.Username?.Trim();
                    var resolvedUsername = string.IsNullOrWhiteSpace(requestUsername)
                        ? "admin"
                        : requestUsername.ToLowerInvariant();
                    var username = $"{tenantCode}_{resolvedUsername}";

                    superAdminUser = new AdminEntity
                    {
                        Id = adminId,
                        Username = username,
                        PasswordHash = passwordHash,
                        Email = email,
                        FirstName = firstName,
                        LastName = lastName,
                        TenantId = tenantId,
                        IsSuperAdmin = false,
                        IsActive = true,
                        IsProtected = true,
                        IsLastSuperAdminInTenant = true,
                        // Account is PRE-ACTIVATED (email already verified via OTP)
                        IsAccountActivated = true,
                        PasswordLastChanged = DateTime.UtcNow,
                    };

                    // Assign super admin role
                    superAdminUser.AdminRoles.Add(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
                            RoleId = superAdminRoleId,
                            TenantId = tenantId,
                            InheritToChildren = true,
                        }
                    );

                    await _adminRepository.AddAsync(superAdminUser, cancellationToken);

                    // Save initial Identity entities (tenant, admin, and roles without permissions yet)
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                },
                ct
            );
        }
        // Matched by type name (not a catch clause on the concrete EF Core type) because the
        // Application layer must not take a compile-time dependency on Microsoft.EntityFrameworkCore;
        // see PayoutSettlementExecutor / TransferAdminCommandHandler for the same convention
        // elsewhere in this codebase. Narrowed to unique-constraint violations only (by inner
        // exception message) so any other DbUpdateException still surfaces as a genuine 500.
        catch (Exception ex)
            when (ex.GetType().Name == "DbUpdateException"
                && (
                    ex.InnerException?.Message.Contains(
                        "UNIQUE",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                    || ex.InnerException?.Message.Contains(
                        "duplicate",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                    || ex.InnerException?.Message.Contains(
                        "unique constraint",
                        StringComparison.OrdinalIgnoreCase
                    ) == true
                )
            )
        {
            _logger.LogInformation(
                ex,
                "Self-service signup: subdomain '{Subdomain}' lost a uniqueness race between the availability check and insert.",
                subdomain
            );
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another."
            );
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 14: Determine checkout mode from checkoutMode hint (set by Host controller)
        //
        // The handler receives checkoutMode as part of the command (set by the controller
        // after it resolved the edition). This avoids a cross-module dependency on
        // IPublicEditionProvider from within Identity.Application.
        // ═══════════════════════════════════════════════════════════════════
        var checkoutMode = (request.CheckoutMode ?? "free").ToLowerInvariant();

        // ── TRIAL / PAID path: Create SignupSession and return checkout mode ──
        if (checkoutMode is "trial" or "checkout")
        {
            var hmacKey = _configuration["SignupSecurity:HmacKey"] ?? jwtSecret;
            if (string.IsNullOrEmpty(hmacKey))
            {
                return Error.Problem(
                    "hmac_not_configured",
                    "Neither SignupSecurity:HmacKey nor Jwt:Secret is configured"
                );
            }

            // Create a signed ref for the frontend to poll
            var sessionRef = GenerateSignupRef(email, hmacKey);

            var pendingTtlHours = _configuration.GetValue<int>("Signup:PendingTtlHours", 24);

            // EditionId arrives encrypted from the public API — decrypt for the opaque snapshot
            var editionGuid =
                _idEncryption.TryDecrypt(request.EditionId ?? string.Empty) ?? Guid.Empty;

            // Opaque snapshot of Entitlements' BillingCycle enum (Monthly=1, Yearly=2) — no cross-module reference
            var billingCycle = string.Equals(
                request.BillingCycle,
                "yearly",
                StringComparison.OrdinalIgnoreCase
            )
                ? 2
                : 1;
            var currency = Enum.TryParse<Core.Domain.Enums.Currency>(
                request.Currency,
                true,
                out var cur
            )
                ? (int)cur
                : (int)Core.Domain.Enums.Currency.USD;

            var session = new SignupSession
            {
                Id = Guid.NewGuid(),
                Ref = sessionRef,
                TenantId = tenantId,
                Email = email,
                EditionId = editionGuid,
                BillingCycle = billingCycle,
                Currency = currency,
                DefaultLocale = request.DefaultLocale ?? "en",
                Status = SignupSessionStatus.Pending,
                ExpiresAt = DateTime.UtcNow.AddHours(pendingTtlHours),
                CreatedAt = DateTime.UtcNow,
            };

            await _signupSessionRepository.AddAsync(session, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Self-service signup Phase 1 complete (checkout mode). TenantId: {TenantId}, "
                    + "AdminId: {AdminId}, Subdomain: {Subdomain}, Mode: {Mode}",
                tenantId,
                adminId,
                subdomain,
                checkoutMode
            );

            _ = _auditService.LogSecurityEventAsync(
                "tenant.self_service_phase1_complete",
                $"Tenant '{request.WorkspaceName}' ({subdomain}) Phase 1 complete — awaiting Stripe checkout",
                CancellationToken.None
            );

            return new SelfServiceSignupResult(
                Mode: "checkout",
                AccessToken: null,
                RefreshToken: null,
                ExpiresAt: null,
                TenantId: _idEncryption.Encrypt(tenantId),
                TenantCode: tenantCode,
                TenantName: request.WorkspaceName.Trim(),
                RedirectUrl: null,
                UserProfile: null,
                CheckoutUrl: null, // Populated by Host after AssignEditionSelfServiceCommand
                SignupRef: sessionRef
            );
        }

        // ── FREE path: Issue JWT immediately ──
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (adminWithRoles == null)
        {
            _logger.LogError(
                "Self-service signup: failed to load admin with roles after creation. AdminId: {AdminId}",
                adminId
            );
            return Error.Problem(
                "signup_failed",
                "An error occurred during signup. Please try again."
            );
        }

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        // Prime the server-side permission cache
        _permissionCache.PrimeCache(
            adminId,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var accessToken = _jwtService.GenerateAdminToken(
            adminId,
            email,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            false // Not must-change-password — fresh signup
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Update last login
        superAdminUser.LastLoginAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        // ── Audit + Welcome Email (fire-and-forget) ──
        _ = _auditService.LogSecurityEventAsync(
            "tenant.self_service_created",
            $"Tenant '{request.WorkspaceName}' ({subdomain}) created via self-service signup (free edition)",
            CancellationToken.None
        );

        _ = Task.Run(
            async () =>
            {
                try
                {
                    await _emailSender
                        .ForRole(EmailSenderRole.Support)
                        .SendTemplatedEmailAsync(
                            email,
                            "WelcomeSelfService",
                            new Dictionary<string, string>
                            {
                                { "TenantName", request.WorkspaceName.Trim() },
                                { "AdminName", firstName },
                                { "Subdomain", subdomain },
                                {
                                    "LoginUrl",
                                    $"https://{subdomain}.{_tenancySettings.PlatformDomain}"
                                },
                            },
                            CancellationToken.None
                        );
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Failed to send welcome email for self-service signup: {EmailHash}",
                        email.GetHashCode()
                    );
                }
            },
            CancellationToken.None
        );

        _logger.LogInformation(
            "Self-service signup completed (free). TenantId: {TenantId}, AdminId: {AdminId}, Subdomain: {Subdomain}",
            tenantId,
            adminId,
            subdomain
        );

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        return new SelfServiceSignupResult(
            Mode: "active",
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            TenantId: _idEncryption.Encrypt(tenantId),
            TenantCode: tenantCode,
            TenantName: request.WorkspaceName.Trim(),
            RedirectUrl: "/",
            UserProfile: userProfile,
            CheckoutUrl: null,
            SignupRef: null
        );
    }

    /// <summary>
    /// Generates a signed, opaque signup reference for the frontend to poll.
    /// Format: base64url(32 random bytes) + "." + base64url(HMAC-SHA256 signature)
    /// The HMAC key is from SignupSecurity:HmacKey (falls back to Jwt:Secret).
    /// </summary>
    private static string GenerateSignupRef(string email, string hmacKey)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var payload = Convert
            .ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var keyBytes = Encoding.UTF8.GetBytes(hmacKey);
        var msgBytes = Encoding.UTF8.GetBytes($"{payload}:{email}");
        var sig = Convert
            .ToBase64String(HMACSHA256.HashData(keyBytes, msgBytes))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return $"{payload}.{sig}";
    }
}
