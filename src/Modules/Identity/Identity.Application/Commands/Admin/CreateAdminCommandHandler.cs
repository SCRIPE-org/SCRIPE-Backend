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
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for create admin command — supports two modes:
/// 1. Email invitation (SendSetupEmail=true): Generates setup token, sends email, blocks login until activated
/// 2. Manual password (SendSetupEmail=false): Uses provided password, optionally forces change on first login
/// </summary>
public sealed class CreateAdminCommandHandler : IRequestHandler<CreateAdminCommand, Result<string>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserGroupRepository _userGroupRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly TenancySettings _tenancySettings;
    private readonly ILogger<CreateAdminCommandHandler> _logger;
    private readonly ILocalizer _l;

    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserGroupRepository userGroupRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ITenantPasswordValidator passwordValidator,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IOptions<TenancySettings> tenancySettings,
        ILogger<CreateAdminCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userGroupRepository = userGroupRepository;
        _tenantRepository = tenantRepository;
        _passwordHasher = passwordHasher;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _passwordValidator = passwordValidator;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _tenancySettings = tenancySettings.Value;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // ===== VALIDATE AT LEAST ONE ROLE OR GROUP =====

        if (
            (request.RoleIds == null || request.RoleIds.Count == 0)
            && (request.UserGroupIds == null || request.UserGroupIds.Count == 0)
        )
        {
            return Error.Validation(ErrorCodes.Required, _l["validation.atLeastOneRoleOrGroup"]);
        }

        // ===== ENFORCE TENANT SETTINGS =====

        // Only validate password against tenant policies in manual mode
        if (!request.SendSetupEmail)
        {
            var passwordResult = await _passwordValidator.ValidateAsync(
                request.Password!,
                request.TenantId,
                ct
            );
            if (passwordResult.IsFailure)
            {
                return Error.Validation(passwordResult.Error.Message);
            }
        }

        // 🔒 SECURITY: ENFORCE SCOPE & QUOTA
        if (request.TenantId.HasValue)
        {
            // 1. Verify Scope Access (Can I create in this tenant?)
            // System admins (TenantId=null) can create anywhere, but we still check data scope if restricted
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "admins.create",
                ct
            );

            // If accessibleTenantIds is null, it means ALL tenants (Super Admin with global scope)
            if (
                accessibleTenantIds != null
                && !accessibleTenantIds.Contains(request.TenantId.Value)
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }

            // 2. Block admin creation if tenant is suspended
            var targetTenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (targetTenant != null && targetTenant.IsSuspended)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, _l["auth.tenantSuspended"]);
            }
        }
        else
        {
            // SECURITY: request.TenantId is null, i.e. the caller is trying to create a GLOBAL
            // admin (IsSuperAdmin=true, TenantId=null). A data-scope-restricted caller must not
            // be able to reach that simply by omitting TenantId -- this branch was previously
            // missing entirely, so the whole scope check above was skipped whenever TenantId was
            // null. Mirrors CreateUserGroupCommandHandler's / CreateRoleCommandHandler's
            // equivalent guard for the same "create a global resource" shape.
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "admins.create",
                ct
            );
            if (accessibleTenantIds != null)
            {
                return Error.Validation(
                    ErrorCodes.RoleInsufficientPriority,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }

        // ===== VALIDATE ALL ROLES EXIST =====

        var roleIds = new List<Guid>();
        if (request.RoleIds != null)
        {
            foreach (var encryptedRoleId in request.RoleIds)
            {
                // A malformed entry becomes Guid.Empty (never a real role id)
                // rather than crashing the request -- it still counts toward
                // roleIds, so it correctly fails the existingRoleIds.Count !=
                // roleIds.Count check below exactly like any other
                // non-existent role id would, preserving the original
                // detection behavior without the crash.
                roleIds.Add(_idEncryption.TryDecrypt(encryptedRoleId) ?? Guid.Empty);
            }

            roleIds = roleIds.Distinct().ToList();

            // SECURITY: existence + SYSTEM_SUPER_ADMIN exclusivity + tenant-compatibility --
            // mirrors the checks AssignRoleToAdminCommandHandler applies when assigning a role
            // to an EXISTING admin. Without this, any caller holding the ordinary admins.create
            // permission could directly link SYSTEM_SUPER_ADMIN (TenantId=null, so it always
            // resolves as "existing" regardless of the caller's own tenant scope) to a
            // brand-new admin, or link a role belonging to a different tenant than this new
            // admin's own request.TenantId.
            var roleValidation = await RoleAssignabilityGuard.ValidateRoleIdsAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                roleIds,
                request.TenantId,
                _l,
                ct
            );
            if (roleValidation.IsFailure)
                return roleValidation.Error;
        }

        // ===== VALIDATE ALL GROUPS EXIST =====

        var groupIds = new List<Guid>();
        if (request.UserGroupIds != null)
        {
            foreach (var encryptedGroupId in request.UserGroupIds)
            {
                // Same treatment as roleIds above: a malformed entry becomes
                // Guid.Empty so it still fails the existingGroupIds.Count !=
                // groupIds.Count check below, rather than crashing.
                groupIds.Add(_idEncryption.TryDecrypt(encryptedGroupId) ?? Guid.Empty);
            }

            groupIds = groupIds.Distinct().ToList();

            // SECURITY: existence + tenant-compatibility + privilege escalation -- a group's
            // linked roles grant their full permission set to every member, so attaching a
            // brand-new admin to an existing, more-privileged group must be gated by the same
            // priority/permission-subset check as a direct role assignment.
            var groupValidation = await RoleAssignabilityGuard.ValidateUserGroupIdsAsync(
                _userGroupRepository,
                _roleRepository,
                _adminRepository,
                _currentUser,
                groupIds,
                request.TenantId,
                _l,
                ct
            );
            if (groupValidation.IsFailure)
                return groupValidation.Error;
        }

        // ===== VALIDATE USERNAME =====

        // Build tenant code prefix
        string prefix = "system";
        Identity.Domain.Entities.Tenant? resolvedTenant = null;
        if (request.TenantId.HasValue)
        {
            resolvedTenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (resolvedTenant != null)
                prefix = resolvedTenant.Code;
        }
        var username = $"{prefix}_{request.Username}";

        if (await _adminRepository.UsernameExistsAsync(username, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.username"] }]
            );
        }

        // ===== VALIDATE EMAIL UNIQUENESS (scoped to same tenant) =====

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var existingByEmail = await _adminRepository.GetByEmailAsync(
                request.Email,
                request.TenantId,
                ct
            );
            if (existingByEmail != null && existingByEmail.TenantId == request.TenantId)
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l["validation.unique", new { field = _l["fields.email"] }]
                );
            }
        }

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        Identity.Domain.Entities.Admin admin = null!;
        string? rawSetupToken = null;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                // 2. Re-check admin quota inside the transaction
                if (request.TenantId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateAdminAsync(
                        request.TenantId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        return Error.Validation(quotaResult.Error.Message);
                    }
                }

                // ===== CREATE ADMIN =====

                // Determine password hash and activation state based on mode
                string passwordHash;
                bool isAccountActivated;
                bool mustChangePassword;
                string? setupTokenHash = null;
                DateTime? setupTokenExpiry = null;

                if (request.SendSetupEmail)
                {
                    // === EMAIL INVITATION MODE ===
                    // Generate unknowable password (blocks login until account setup)
                    var randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                    passwordHash = _passwordHasher.Hash(randomPassword);
                    isAccountActivated = false;
                    mustChangePassword = false; // They'll set their own password via setup link

                    // Generate setup token
                    rawSetupToken = GenerateSecureToken();
                    setupTokenHash = HashToken(rawSetupToken);
                    setupTokenExpiry = DateTime.UtcNow.AddHours(24);
                }
                else
                {
                    // === MANUAL PASSWORD MODE ===
                    passwordHash = _passwordHasher.Hash(request.Password!);
                    isAccountActivated = true;
                    mustChangePassword = request.MustChangePassword;
                }

                admin = new Identity.Domain.Entities.Admin
                {
                    Id = Guid.NewGuid(),
                    Username = username, // Already prefixed with tenant code
                    PasswordHash = passwordHash,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    PhoneNumber = request.PhoneNumber,
                    Email = request.Email ?? string.Empty,
                    Notes = request.Notes,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    TenantId = request.TenantId,
                    IsSuperAdmin = request.TenantId == null, // System admin if no tenant
                    PasswordLastChanged = request.SendSetupEmail ? null : DateTime.UtcNow,
                    IsAccountActivated = isAccountActivated,
                    MustChangePassword = mustChangePassword,
                    AccountSetupTokenHash = setupTokenHash,
                    AccountSetupTokenExpiry = setupTokenExpiry,
                };

                // ===== ASSIGN ALL ROLES =====

                foreach (var roleId in roleIds)
                {
                    admin.AdminRoles.Add(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = admin.Id,
                            RoleId = roleId,
                            TenantId = request.TenantId, // Critical: scopes the role to the tenant
                            InheritToChildren = true,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }

                // ===== ASSIGN ALL GROUPS =====
                foreach (var groupId in groupIds)
                {
                    admin.AdminUserGroups.Add(
                        new AdminUserGroup
                        {
                            Id = Guid.NewGuid(),
                            AdminId = admin.Id,
                            UserGroupId = groupId,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }

                await _adminRepository.AddAsync(admin, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return _idEncryption.Encrypt(admin.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        // Notify quota counter system of the new admin (outside transaction, after commit)
        if (request.TenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(request.TenantId.Value, "admin", ct);

        // ===== SEND SETUP EMAIL (fire-and-forget, after commit) =====
        if (
            request.SendSetupEmail
            && rawSetupToken != null
            && !string.IsNullOrWhiteSpace(request.Email)
        )
        {
            _ = Task.Run(
                async () =>
                {
                    try
                    {
                        var setupPath =
                            $"setup-account?token={Uri.EscapeDataString(rawSetupToken)}";
                        string accountSetupUrl;

                        if (resolvedTenant != null)
                        {
                            // Tenant admin — use tenant-specific URL
                            accountSetupUrl = await _urlResolver.GetTenantUrlAsync(
                                resolvedTenant.Id,
                                resolvedTenant.Code,
                                setupPath,
                                CancellationToken.None
                            );
                        }
                        else
                        {
                            // System admin — use platform root URL
                            accountSetupUrl = _urlResolver.GetPlatformUrl(setupPath);
                        }

                        _logger.LogInformation(
                            "[DEV] Account setup URL for admin {AdminId} ({Username}): {SetupUrl}",
                            admin.Id,
                            username,
                            accountSetupUrl
                        );

                        var tenantName = resolvedTenant?.Name ?? "SCRIPE Platform";
                        await _emailSender
                            .ForRole(EmailSenderRole.Support)
                            .SendTemplatedEmailAsync(
                                request.Email.Trim().ToLowerInvariant(),
                                "AccountSetup",
                                new Dictionary<string, string>
                                {
                                    { "TenantName", tenantName },
                                    { "Username", username },
                                    { "SetupUrl", accountSetupUrl },
                                    { "ExpiryHours", "24" },
                                },
                                CancellationToken.None
                            );

                        _logger.LogInformation(
                            "Sent account setup email for admin {AdminId}",
                            admin.Id
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed to send account setup email for admin {AdminId}",
                            admin.Id
                        );
                    }
                },
                CancellationToken.None
            );
        }

        return txResult;
    }

    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
