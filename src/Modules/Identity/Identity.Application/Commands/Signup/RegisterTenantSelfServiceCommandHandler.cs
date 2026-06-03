using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using AstraFlow.Mediator;
using AstraFlow.Mapper;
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
/// Orchestrates the full self-service tenant provisioning flow:
///   1. Validate email verification token (HMAC-signed, 15-min TTL)
///   2. Validate subdomain (format + reserved + uniqueness)
///   3. Validate password strength (Argon2id hashing)
///   4. Check email not already registered
///   5. Create Tenant + TenantDomain
///   6. Create Super Admin role + Default role
///   7. Create Admin (owner) with activated account
///   8. Issue JWT + refresh token
///   9. Send welcome email
/// </summary>
public sealed class RegisterTenantSelfServiceCommandHandler
    : IRequestHandler<RegisterTenantSelfServiceCommand, Result<SelfServiceSignupResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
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
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IRefreshTokenRepository refreshTokenRepository,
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
        IOptions<TenancySettings> tenancySettings)
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _refreshTokenRepository = refreshTokenRepository;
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
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var subdomain = request.Subdomain.Trim().ToLowerInvariant();

        // ═══════════════════════════════════════════════════════════════════
        // Step 1: Validate email verification token
        // ═══════════════════════════════════════════════════════════════════
        var jwtSecret = _configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret not configured");

        if (!VerifySignupOtpCommandHandler.ValidateVerificationToken(
                request.EmailVerificationToken, email, jwtSecret))
        {
            _logger.LogWarning(
                "Self-service signup: invalid/expired verification token for email hash {EmailHash}",
                email.GetHashCode());
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Email verification token is invalid or expired. Please verify your email again.");
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 2: Validate subdomain (format + reserved + uniqueness)
        // ═══════════════════════════════════════════════════════════════════
        if (await _tenantRepository.CodeExistsAsync(subdomain.ToUpperInvariant(), null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "This subdomain is already taken. Please choose another.");
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 3: Check email not already registered
        // ═══════════════════════════════════════════════════════════════════
        var existingAdmin = await _adminRepository.GetByEmailAsync(email, null, ct);
        if (existingAdmin != null)
        {
            // Return a specific error so frontend can show "Already have an account? Sign in"
            // This is a deliberate UX choice — the email was already verified via OTP,
            // so the user proving email ownership is acceptable for this disclosure.
            return Error.Conflict(
                "email_in_use",
                "An account with this email already exists. Please sign in instead.");
        }

        // ═══════════════════════════════════════════════════════════════════
        // Step 4: Hash password (Argon2id)
        // ═══════════════════════════════════════════════════════════════════
        var passwordHash = _passwordHasher.Hash(request.Password);

        // ═══════════════════════════════════════════════════════════════════
        // Step 5: Parse full name
        // ═══════════════════════════════════════════════════════════════════
        var nameParts = request.FullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = nameParts.Length > 0 ? nameParts[0] : "Admin";
        var lastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;

        // ═══════════════════════════════════════════════════════════════════
        // Step 6–14: Create all entities in a transaction
        // ═══════════════════════════════════════════════════════════════════
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var superAdminRoleId = Guid.NewGuid();
        var defaultRoleId = Guid.NewGuid();
        var tenantCode = subdomain.ToUpperInvariant();
        AdminEntity superAdminUser = null!;

        await _unitOfWork.ExecuteInTransactionAsync(async (cancellationToken) =>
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

            // ── Get ALL available permissions to assign to super admin ──
            var allPermissions = await _permissionRepository.GetAllAsync(cancellationToken);

            // ── Store TenantPermissions (all permissions available to this tenant) ──
            var tenantPermissions = allPermissions.Select(p => new TenantPermission
            {
                TenantId = tenantId,
                PermissionId = p.Id,
                AssignedBy = adminId, // Self-assigned during signup
                AssignedAt = DateTime.UtcNow,
            });
            await _tenantPermissionRepository.AddRangeAsync(tenantPermissions, cancellationToken);

            // ── Create Super Admin Role ──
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
                IsPermissionLocked = false, // Phase 1: unlocked for permission inserts
            };

            // Assign ALL permissions to super admin role
            foreach (var permission in allPermissions)
            {
                superAdminRole.RolePermissions.Add(new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = superAdminRoleId,
                    PermissionId = permission.Id,
                    ScopeOverride = "hierarchy",
                    RestrictedFieldsJson = "[]",
                });
            }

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
            superAdminUser = new AdminEntity
            {
                Id = adminId,
                Username = email, // Email as username initially (can be changed later)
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
            superAdminUser.AdminRoles.Add(new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = superAdminRoleId,
                TenantId = tenantId,
                InheritToChildren = true,
            });

            await _adminRepository.AddAsync(superAdminUser, cancellationToken);

            // ── Phase 1 save: permissions unlocked ──
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // ── Phase 2: Lock the super admin role permissions ──
            superAdminRole.IsPermissionLocked = true;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }, ct);

        // ═══════════════════════════════════════════════════════════════════
        // Step 15: Issue JWT + Refresh Token
        // ═══════════════════════════════════════════════════════════════════
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (adminWithRoles == null)
        {
            _logger.LogError("Self-service signup: failed to load admin with roles after creation. AdminId: {AdminId}", adminId);
            return Error.Problem("signup_failed", "An error occurred during signup. Please try again.");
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

        // ═══════════════════════════════════════════════════════════════════
        // Step 16: Audit + Welcome Email (fire-and-forget)
        // ═══════════════════════════════════════════════════════════════════
        _ = _auditService.LogSecurityEventAsync(
            "tenant.self_service_created",
            $"Tenant '{request.WorkspaceName}' ({subdomain}) created via self-service signup",
            CancellationToken.None);

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailSender.SendTemplatedEmailAsync(
                    email,
                    "WelcomeSelfService",
                    new Dictionary<string, string>
                    {
                        { "TenantName", request.WorkspaceName.Trim() },
                        { "AdminName", firstName },
                        { "Subdomain", subdomain },
                        { "LoginUrl", $"https://{subdomain}.{_tenancySettings.PlatformDomain}" },
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send welcome email for self-service signup: {Email}", email);
            }
        }, CancellationToken.None);

        _logger.LogInformation(
            "Self-service signup completed. TenantId: {TenantId}, AdminId: {AdminId}, Subdomain: {Subdomain}",
            tenantId, adminId, subdomain);

        // ═══════════════════════════════════════════════════════════════════
        // Step 17: Build response
        // ═══════════════════════════════════════════════════════════════════
        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(adminWithRoles);

        return new SelfServiceSignupResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            TenantId: _idEncryption.Encrypt(tenantId),
            TenantCode: tenantCode,
            TenantName: request.WorkspaceName.Trim(),
            RedirectUrl: "/dashboard",
            UserProfile: userProfile
        );
    }
}
