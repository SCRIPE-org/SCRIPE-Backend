// FILE-EXCEPTION: file length
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for CreateTenantCommand.
/// Implements a multi-step Saga pattern:
///   1. Identity: Create Tenant + TenantSettings + 2 Roles + Admin user (no permissions yet)
///   2. Entitlements: Assign edition via AssignEditionCommand
///     → creates TenantSubscription → publishes SubscriptionChangedEvent
///     → Identity.SubscriptionChangedEventHandler syncs permissions from edition features
///     → SyncSuperAdminRolePermissionsAsync populates the super admin role
/// Permissions come EXCLUSIVELY from the edition's features — no manual AvailablePermissionIds.
/// </summary>
public sealed class CreateTenantCommandHandler
    : IRequestHandler<CreateTenantCommand, Result<CreateTenantResult>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEmailQueue _emailQueue;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IAuditService _auditService;
    private readonly ILogger<CreateTenantCommandHandler> _logger;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly ITenantCryptographicProvisioner? _cryptoProvisioner;
    private readonly ITenantSubscriptionManager? _subscriptionManager;
    private readonly ISender? _mediator;

    public CreateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        IFeatureChecker featureChecker,
        IEmailQueue emailQueue,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IOptions<TenancySettings> tenancySettings,
        ITenantUrlResolver urlResolver,
        IAuditService auditService,
        ILogger<CreateTenantCommandHandler> logger,
        ISetupAccountCustomFieldService? customFieldService = null,
        ITenantCryptographicProvisioner? cryptoProvisioner = null,
        ITenantSubscriptionManager? subscriptionManager = null,
        ISender? mediator = null
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _featureChecker = featureChecker;
        _emailQueue = emailQueue;
        _currentUser = currentUser;
        _l = localizer;
        _tenancySettings = tenancySettings.Value;
        _urlResolver = urlResolver;
        _auditService = auditService;
        _logger = logger;
        _customFieldService = customFieldService;
        _cryptoProvisioner = cryptoProvisioner;
        _subscriptionManager = subscriptionManager;
        _mediator = mediator;
    }

    public async Task<Result<CreateTenantResult>> Handle(
        CreateTenantCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.HasPermission("tenants.create"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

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
            CountryCode = request.CountryCode?.ToUpperInvariant(),
            TimeZone = request.TimeZone,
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
            resolvedParentId = _idEncryption.TryDecrypt(request.ParentTenantId);
            if (resolvedParentId is null || resolvedParentId == Guid.Empty)
            {
                return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));
            }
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
            if (!_currentUser.CanAccessTenant(resolvedParentId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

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
        else if (!_currentUser.CanAccessTenant(null))
        {
            // Creating a root tenant is a platform operation; a tenantless ordinary
            // admin's unrestricted all-tenants data scope does not confer that authority.
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // === PERMISSIONS ===
        // GAP-C2 FIX: Permissions are no longer manually assigned during tenant creation.
        // They flow exclusively from the edition's features via the SubscriptionChangedEvent bridge:
        //   AssignEditionCommand → SubscriptionChangedEvent → SyncPermissionsForModulesAsync
        //   → TenantPermissions populated → SyncSuperAdminRolePermissionsAsync → role gets all perms
        // The super admin role starts with 0 permissions and is populated after edition assignment.

        // === GENERATE ACCOUNT SETUP TOKEN (before transaction — pure crypto) ===
        var rawToken = GenerateSecureToken();
        var tokenHash = HashToken(rawToken);
        var tokenExpiry = DateTime.UtcNow.AddHours(24);

        // === RESOLVE ADMIN USERNAME ===
        var tenantCodeLower = request.Code.ToLowerInvariant();
        var adminUsername = string.IsNullOrWhiteSpace(request.AdminUsername)
            ? $"{tenantCodeLower}_admin" // Auto-generate
            : $"{tenantCodeLower}_{request.AdminUsername}"; // Manual with prefix

        // === DECLARE HERE SO IT'S ACCESSIBLE AFTER TRANSACTION ===
        Identity.Domain.Entities.Admin superAdminUser = null!;

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async (cancellationToken) =>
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
                            var rollbackEx = new InvalidOperationException(
                                quotaResult.Error.Message
                            );
                            throw rollbackEx;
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
                        CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null,
                    };
                    tenant.Domains.Add(autoDomain);

                    // GAP-C3 FIX: Create TenantSettings eagerly — prevents NRE on tenant.Settings.X access.
                    // All quota and security defaults are handled by property initializers in TenantSettings.cs.
                    var tenantSettings = new TenantSettings
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenant.Id,
                        CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null,
                        CustomFeaturesJson = !string.IsNullOrWhiteSpace(request.OrganizationType)
                            ? System.Text.Json.JsonSerializer.Serialize(
                                new { archetype = request.OrganizationType, _schemaVersion = 1 }
                            )
                            : null,
                    };
                    tenant.Settings = tenantSettings;

                    // GAP-C2 FIX: NO manual TenantPermissions here.
                    // Permissions are populated by the Entitlements bridge AFTER edition assignment.

                    // === AUTO-CREATE ROLES ===

                    // 1. Create {CODE}_SUPER_ADMIN role — starts with 0 permissions.
                    // GAP-C2 FIX: Permissions are populated AFTER edition assignment via the bridge:
                    //   AssignEditionCommand → SubscriptionChangedEvent → SyncSuperAdminRolePermissionsAsync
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
                        IsPermissionLocked = false, // Unlocked initially so Guardian trigger allows permission inserts later
                    };
                    // No RolePermissions added here — SubscriptionChangedEventHandler will populate them.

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

                    var firstName = !string.IsNullOrWhiteSpace(request.AdminFirstName)
                        ? request.AdminFirstName.Trim()
                        : "Super";

                    var lastName = !string.IsNullOrWhiteSpace(request.AdminLastName)
                        ? request.AdminLastName.Trim()
                        : (!string.IsNullOrWhiteSpace(request.AdminFirstName) ? "" : "Admin");

                    var phoneNumber = !string.IsNullOrWhiteSpace(request.AdminPhoneNumber)
                        ? request.AdminPhoneNumber.Trim()
                        : null;

                    superAdminUser = new Identity.Domain.Entities.Admin
                    {
                        Id = Guid.NewGuid(),
                        Username = adminUsername,
                        PasswordHash = randomPasswordHash,
                        Email = request.AdminEmail.Trim().ToLowerInvariant(),
                        FirstName = firstName,
                        LastName = lastName,
                        PhoneNumber = phoneNumber,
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

                    // ── Initial Save with permissions unlocked ──
                    await _unitOfWork.SaveChangesAsync(cancellationToken);

                    // ── Lock the SuperAdmin role permissions after creation ──
                    superAdminRole.IsPermissionLocked = true;
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                },
                ct
            );
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains(
                    "UNIQUE",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "duplicate",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "unique constraint",
                    StringComparison.OrdinalIgnoreCase
                ) == true
            )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("tenant"));
        }

        // Guard: transaction must have assigned superAdminUser; null means it threw before assignment
        if (superAdminUser is null)
            return Error.Problem(
                "tenant.createFailed",
                "Tenant transaction completed but admin user was not created."
            );

        // Notify quota counter system of the new sub-tenant (outside transaction, after commit)
        if (resolvedParentId.HasValue)
            await _quotaService.OnResourceCreatedAsync(resolvedParentId.Value, "subtenant", ct);

        // GAP-L2 FIX: Notify quota system of the auto-created admin and 2 roles within the new tenant.
        // Without these calls, the tenant's admin/role counters start at 0 while the real count is 1/2.
        await _quotaService.OnResourceCreatedAsync(tenant.Id, "admin", ct);
        await _quotaService.OnResourceCreatedAsync(tenant.Id, "role", ct);
        await _quotaService.OnResourceCreatedAsync(tenant.Id, "role", ct); // x2: super admin + default

        // === AUTO-PROVISION TENANT CRYPTOGRAPHIC ENVELOPE KEY ===
        if (_cryptoProvisioner != null)
        {
            try
            {
                var provResult = await _cryptoProvisioner.ProvisionTenantKeyAsync(
                    tenant.Id,
                    tenant.Code,
                    ct
                );
                if (provResult.IsFailure)
                {
                    _logger.LogWarning(
                        "Auto-provisioning cryptographic key for tenant {TenantId} failed: {Error}",
                        tenant.Id,
                        provResult.Error.Message
                    );
                }
            }
            catch (Exception provEx)
            {
                _logger.LogWarning(
                    provEx,
                    "Unexpected error during cryptographic key auto-provisioning for tenant {TenantId}",
                    tenant.Id
                );
            }
        }

        // === PERSIST INITIAL ADMINISTRATOR CUSTOM FIELD VALUES ===
        if (_customFieldService != null && request.AdminCustomFieldValues is { Count: > 0 })
        {
            try
            {
                var cfResult = await _customFieldService.SaveFieldsFromSetupAsync(
                    "identity.admin",
                    superAdminUser.Id,
                    tenant.Id,
                    request.AdminCustomFieldValues,
                    ct
                );
                if (cfResult.IsFailure)
                {
                    _logger.LogWarning(
                        "Failed to save administrator custom fields during tenant creation for admin {AdminId}: {Error}",
                        superAdminUser.Id,
                        cfResult.Error.Message
                    );
                }
            }
            catch (Exception cfEx)
            {
                _logger.LogError(
                    cfEx,
                    "Unexpected error saving administrator custom fields during tenant creation for admin {AdminId}",
                    superAdminUser.Id
                );
            }
        }

        var encryptedTenantId = _idEncryption.Encrypt(tenant.Id);
        string? subscriptionId = null;
        if (
            request.AssignEditionOnCreate
            && !string.IsNullOrWhiteSpace(request.EditionId)
            && _subscriptionManager is not null
        )
        {
            var assignResult = await _subscriptionManager.AssignEditionAsync(
                tenantId: encryptedTenantId,
                editionId: request.EditionId,
                subscriptionType: request.SubscriptionType,
                endDate: null,
                currency: string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency,
                skipPayment: request.SkipPayment,
                negotiatedAmount: request.NegotiatedAmount,
                negotiatedCurrency: request.NegotiatedCurrency,
                ct: ct,
                promoCode: request.PromoCode,
                promotionId: request.PromotionId
            );

            if (assignResult.IsSuccess)
            {
                subscriptionId = assignResult.Value;
            }
            else
            {
                _logger.LogWarning(
                    "Edition assignment failed for Tenant {TenantId}: {Error} — rolling back tenant creation",
                    encryptedTenantId,
                    assignResult.Error.Message
                );

                if (_mediator is not null)
                {
                    await _mediator.Send(new RollbackTenantCreationCommand(encryptedTenantId), ct);
                }

                return assignResult.Error;
            }
        }

        // === BUILD ACCOUNT SETUP URL (subdomain-aware: production vs dev) ===
        // Production: https://acme.scripe.org/setup-account?token=...
        // Dev: http://localhost:3000/setup-account?token=...&_tenant=ACME
        var setupPath = $"setup-account?token={Uri.EscapeDataString(rawToken)}";
        var accountSetupUrl = await _urlResolver.GetTenantUrlAsync(
            tenant.Id,
            tenant.Code,
            setupPath,
            ct
        );

        // === QUEUE ACCOUNT SETUP EMAIL (after commit) ===
        // Hangfire-backed deployments persist this queued email and retry it.
        try
        {
            await _emailQueue.QueueEmailAsync(
                new EmailMessage(
                    To: request.AdminEmail.Trim().ToLowerInvariant(),
                    Subject: "Set up your SCRIPE admin account",
                    Body: string.Empty,
                    TemplateName: "AccountSetup",
                    TemplateData: new Dictionary<string, string>
                    {
                        { "TenantName", tenant.Name },
                        { "Username", adminUsername },
                        { "SetupUrl", accountSetupUrl },
                        { "ExpiryHours", "24" },
                    },
                    SenderRole: EmailSenderRole.Support
                ),
                ct
            );

            _logger.LogInformation("Queued account setup email for tenant {TenantId}", tenant.Id);
        }
        catch (Exception emailEx)
        {
            // Email is non-critical — admin can resend from the tenant details page.
            _logger.LogError(
                emailEx,
                "Failed to queue account setup email for tenant {TenantId}. "
                    + "Admin can trigger a resend from the tenant details page.",
                tenant.Id
            );
        }

        // Audit tenant creation without logging recipient email or using detached work.
        try
        {
            await _auditService.LogSecurityEventAsync(
                "tenant.admin_created",
                $"Tenant '{tenant.Name}' ({tenant.Code}) created by admin {_currentUser.Id}. "
                    + $"AdminUser: {adminUsername}.",
                ct
            );
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Failed to write tenant creation audit event for tenant {TenantId}",
                tenant.Id
            );
        }

        return new CreateTenantResult(
            TenantId: encryptedTenantId,
            AdminId: _idEncryption.Encrypt(superAdminUser.Id),
            AdminUsername: adminUsername,
            AdminEmail: request.AdminEmail.Trim().ToLowerInvariant(),
            AccountSetupUrl: accountSetupUrl,
            SubscriptionId: subscriptionId,
            EditionAssignmentError: null
        );
    }

    /// <summary>
    /// Generate a cryptographically secure random token (URL-safe base64, 32 bytes).
    /// </summary>
    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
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
