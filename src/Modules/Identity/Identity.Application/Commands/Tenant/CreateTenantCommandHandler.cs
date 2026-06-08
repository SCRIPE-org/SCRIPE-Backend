using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for CreateTenantCommand.
/// Implements:
/// - Permission validation (creator can only assign permissions they have)
/// - Store TenantPermissions
/// - Auto-create {CODE}_SUPER_ADMIN role with all selected permissions
/// - Auto-create {CODE}_DEFAULT role with 0 permissions
/// - Auto-create a locked admin user with setup token (no plaintext password)
/// - Send account setup email with secure, time-limited activation link
/// </summary>
public sealed class CreateTenantCommandHandler : IRequestHandler<CreateTenantCommand, Result<CreateTenantResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;
    private readonly ITenantUrlResolver _urlResolver;

    public CreateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        IFeatureChecker featureChecker,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IOptions<TenancySettings> tenancySettings,
        ITenantUrlResolver urlResolver
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _featureChecker = featureChecker;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _l = localizer;
        _tenancySettings = tenancySettings.Value;
        _urlResolver = urlResolver;
    }

    public async Task<Result<CreateTenantResult>> Handle(CreateTenantCommand request, CancellationToken ct)
    {
        // Check code uniqueness
        if (await _tenantRepository.CodeExistsAsync(request.Code, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        var tenant = new Identity.Domain.Entities.Tenant
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = request.Code.ToUpperInvariant(),
            Description = request.Description,
            Address = request.Address,
            IsActive = true,
            HierarchyLevel = 0,
            HierarchyPath = "/",
        };

        // Determine the parent tenant:
        // 1. If explicitly specified in request, use that
        // 2. If user is a tenant admin (has ClaimTenantId), default to their HOME tenant
        //    We use ClaimTenantId (not TenantId) to avoid parenting under drilled-down context
        // 3. Otherwise create as root (system admins only)
        Guid? resolvedParentId = null;

        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            // Explicit parent specified
            resolvedParentId = _idEncryption.Decrypt(request.ParentTenantId);
        }
        else if (_currentUser.ClaimTenantId.HasValue)
        {
            // Tenant admin creating without parent - default to their HOME tenant
            // NOT the drilled-down context tenant
            resolvedParentId = _currentUser.ClaimTenantId.Value;
        }

        // Handle parent tenant relationship
        if (resolvedParentId.HasValue)
        {
            var parent = await _tenantRepository.GetByIdAsync(resolvedParentId.Value, ct);
            if (parent == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            // Validate Data Scope for Parent Tenant
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "tenants.create",
                ct
            );
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(parent.Id))
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
                }
            }

            tenant.ParentTenantId = resolvedParentId.Value;
            tenant.HierarchyLevel = parent.HierarchyLevel + 1;
            tenant.HierarchyPath = $"{parent.HierarchyPath}{parent.Id}/";

            // ── MaxHierarchyDepth enforcement ──
            var maxDepth = await _featureChecker.GetLimitAsync(
                resolvedParentId.Value,
                "Tenancy.MaxDepth",
                ct
            );
            if (maxDepth != -1 && tenant.HierarchyLevel > maxDepth)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l[
                        "quota.maxHierarchyDepth",
                        new { current = tenant.HierarchyLevel, max = maxDepth }
                    ]
                );
            }
        }

        // === PERMISSION VALIDATION (before transaction — read-only, no lock needed) ===
        var assignedPermissionIds = new List<Guid>();

        if (request.AvailablePermissionIds != null && request.AvailablePermissionIds.Count > 0)
        {
            // 🔒 SECURITY: Validate permissions are subset of creator's permissions
            var creatorPermissions = _currentUser.Permissions.ToHashSet(
                StringComparer.OrdinalIgnoreCase
            );
            var allPermissions = await _permissionRepository.GetAllAsync(ct);
            var permissionLookup = allPermissions.ToDictionary(p => p.Id, p => p);

            foreach (var encryptedPermissionId in request.AvailablePermissionIds)
            {
                var permissionId = _idEncryption.Decrypt(encryptedPermissionId);
                if (!permissionLookup.TryGetValue(permissionId, out var permission))
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
                }

                // System SuperAdmin (ClaimTenantId = null) can assign any permission
                if (_currentUser.ClaimTenantId != null)
                {
                    if (!creatorPermissions.Contains(permission.PermissionCode))
                    {
                        return Error.Forbidden(
                            ErrorCodes.PermissionEscalation,
                            _l[
                                "role.permissionEscalation",
                                new { permission = permission.PermissionCode }
                            ]
                        );
                    }
                }

                assignedPermissionIds.Add(permissionId);
            }
        }

        // === GENERATE ACCOUNT SETUP TOKEN (before transaction — pure crypto) ===
        var rawToken = GenerateSecureToken();
        var tokenHash = HashToken(rawToken);
        var tokenExpiry = DateTime.UtcNow.AddHours(24);

        // === RESOLVE ADMIN USERNAME ===
        var tenantCodeLower = request.Code.ToLowerInvariant();
        var adminUsername = string.IsNullOrWhiteSpace(request.AdminUsername)
            ? $"{tenantCodeLower}_admin"                        // Auto-generate
            : $"{tenantCodeLower}_{request.AdminUsername}";     // Manual with prefix

        // === DECLARE HERE SO IT'S ACCESSIBLE AFTER TRANSACTION ===
        Identity.Domain.Entities.Admin superAdminUser = null!;

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async (cancellationToken) =>
            {
                // Check sub-tenant quota INSIDE the transaction (holds row lock)
                if (resolvedParentId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateSubTenantAsync(
                        resolvedParentId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        throw new InvalidOperationException(quotaResult.Error.Message);
                    }
                }

                // === ADD ENTITIES TO CHANGE TRACKER ===
                await _tenantRepository.AddAsync(tenant, cancellationToken);

                // ===== AUTO-GENERATE SUBDOMAIN (Shopify-like pattern) =====
                var platformDomain = _tenancySettings.PlatformDomain;
                var autoDomain = new Identity.Domain.Entities.TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    Domain = $"{tenant.Code.ToLowerInvariant()}.{platformDomain}",
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerifiedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null
                };
                tenant.Domains.Add(autoDomain);

                // Store TenantPermissions
                if (assignedPermissionIds.Count > 0)
                {
                    var tenantPermissions = assignedPermissionIds.Select(pid => new TenantPermission
                    {
                        TenantId = tenant.Id,
                        PermissionId = pid,
                        AssignedBy = _currentUser.Id ?? Guid.Empty,
                        AssignedAt = DateTime.UtcNow,
                    });
                    await _tenantPermissionRepository.AddRangeAsync(tenantPermissions, cancellationToken);
                }

                // === AUTO-CREATE ROLES ===

                // 1. Create {CODE}_SUPER_ADMIN role with ALL selected permissions
                var superAdminRole = new Identity.Domain.Entities.Role
                {
                    Id = Guid.NewGuid(),
                    Code = $"{tenant.Code}_SUPER_ADMIN",
                    NameEn = $"{tenant.Name} Super Admin",
                    NameAr = $"مدير {tenant.Name} الأعلى",
                    TenantId = tenant.Id,
                    Priority = 1,
                    IsSystem = true,
                    IsDeletable = false,
                    IsActive = true,
                    // Guardian protection flags
                    IsTenantSuperAdmin = true,
                    IsPermissionLocked = false, // Phase 1: UNLOCKED so Guardian trigger allows permission inserts
                };

                // Assign all selected permissions to SuperAdmin role
                foreach (var permissionId in assignedPermissionIds)
                {
                    superAdminRole.RolePermissions.Add(
                        new Identity.Domain.Entities.RolePermission
                        {
                            Id = Guid.NewGuid(),
                            RoleId = superAdminRole.Id,
                            PermissionId = permissionId,
                            ScopeOverride = "hierarchy",
                            RestrictedFieldsJson = "[]",
                        }
                    );
                }

                await _roleRepository.AddAsync(superAdminRole, cancellationToken);

                // 2. Create {CODE}_DEFAULT role with 0 permissions
                var defaultRole = new Identity.Domain.Entities.Role
                {
                    Id = Guid.NewGuid(),
                    Code = $"{tenant.Code}_DEFAULT",
                    NameEn = $"{tenant.Name} Default",
                    NameAr = $"الافتراضي لـ {tenant.Name}",
                    TenantId = tenant.Id,
                    Priority = 999,
                    IsSystem = true,
                    IsDeletable = false,
                    IsActive = true,
                    IsDefaultRole = true,
                };

                await _roleRepository.AddAsync(defaultRole, cancellationToken);

                // === AUTO-CREATE LOCKED ADMIN USER (no plaintext password) ===
                // Password is a random hash — admin cannot log in until account setup is complete
                var randomPasswordHash = _passwordHasher.Hash(GenerateSecureToken());

                superAdminUser = new Identity.Domain.Entities.Admin
                {
                    Id = Guid.NewGuid(),
                    Username = adminUsername,
                    PasswordHash = randomPasswordHash,
                    Email = request.AdminEmail.Trim().ToLowerInvariant(),
                    FirstName = "Super",
                    LastName = "Admin",
                    TenantId = tenant.Id,
                    IsSuperAdmin = false,
                    IsActive = true,
                    IsProtected = true,
                    IsLastSuperAdminInTenant = true,
                    // Account setup token fields
                    IsAccountActivated = false,
                    AccountSetupTokenHash = tokenHash,
                    AccountSetupTokenExpiry = tokenExpiry,
                };

                superAdminUser.AdminRoles.Add(
                    new Identity.Domain.Entities.AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = superAdminUser.Id,
                        RoleId = superAdminRole.Id,
                        TenantId = tenant.Id,
                        InheritToChildren = true,
                        AssignedBy = _currentUser.Id,
                    }
                );

                await _adminRepository.AddAsync(superAdminUser, cancellationToken);

                // ── Phase 1: Save with permissions UNLOCKED ──
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // ── Phase 2: Now LOCK the SuperAdmin role permissions ──
                superAdminRole.IsPermissionLocked = true;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }, ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        // Guard: transaction must have assigned superAdminUser; null means it threw before assignment
        if (superAdminUser is null)
            return Error.Problem("tenant.createFailed", "Tenant transaction completed but admin user was not created.");

        // Notify quota counter system of the new sub-tenant (outside transaction, after commit)
        if (resolvedParentId.HasValue)
            await _quotaService.OnResourceCreatedAsync(resolvedParentId.Value, "subtenant", ct);

        // === BUILD ACCOUNT SETUP URL (subdomain-aware: production vs dev) ===
        // Production: https://acme.scripe.org/setup-account?token=...
        // Dev: http://localhost:3000/setup-account?token=...&_tenant=ACME
        var setupPath = $"setup-account?token={Uri.EscapeDataString(rawToken)}";
        var accountSetupUrl = await _urlResolver.GetTenantUrlAsync(tenant.Id, tenant.Code, setupPath, ct);

        // === SEND ACCOUNT SETUP EMAIL (fire-and-forget, after commit) ===
        _ = Task.Run(async () =>
        {
            try
            {
                await _emailSender.SendTemplatedEmailAsync(
                    request.AdminEmail.Trim().ToLowerInvariant(),
                    "AccountSetup",
                    new Dictionary<string, string>
                    {
                        { "TenantName", tenant.Name },
                        { "Username", adminUsername },
                        { "SetupUrl", accountSetupUrl },
                        { "ExpiryHours", "24" },
                    },
                    CancellationToken.None
                );
            }
            catch
            {
                // Email failure is non-critical — admin can request resend
            }
        }, CancellationToken.None);

        return new CreateTenantResult(
            TenantId: _idEncryption.Encrypt(tenant.Id),
            AdminId: _idEncryption.Encrypt(superAdminUser.Id),
            AdminUsername: adminUsername,
            AdminEmail: request.AdminEmail.Trim().ToLowerInvariant(),
            AccountSetupUrl: accountSetupUrl,
            SubscriptionId: null // Will be populated when edition assignment is implemented
        );
    }

    /// <summary>
    /// Generate a cryptographically secure random token (URL-safe base64, 32 bytes).
    /// </summary>
    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    /// <summary>
    /// Hash a token using SHA256 for storage (never store raw tokens).
    /// </summary>
    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
