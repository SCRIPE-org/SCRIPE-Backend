using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for create admin command
/// Enforces tenant-specific password policies and quota limits.
/// </summary>
public sealed class CreateAdminCommandHandler : ICommandHandler<CreateAdminCommand, string>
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

        // 1. Validate password against tenant security policies
        var passwordResult = await _passwordValidator.ValidateAsync(
            request.Password,
            request.TenantId,
            ct
        );
        if (passwordResult.IsFailure)
        {
            return Error.Validation(passwordResult.Error.Message);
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

        // ===== VALIDATE ALL ROLES EXIST =====

        var roleIds = new List<Guid>();
        if (request.RoleIds != null)
        {
            foreach (var encryptedRoleId in request.RoleIds)
            {
                var roleId = _idEncryption.Decrypt(encryptedRoleId);
                var role = await _roleRepository.GetByIdAsync(roleId, ct);
                if (role == null)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
                }
                roleIds.Add(roleId);
            }
        }

        // ===== VALIDATE ALL GROUPS EXIST =====

        var groupIds = new List<Guid>();
        if (request.UserGroupIds != null)
        {
            foreach (var encryptedGroupId in request.UserGroupIds)
            {
                var groupId = _idEncryption.Decrypt(encryptedGroupId);
                var group = await _userGroupRepository.GetByIdAsync(groupId, ct);
                if (group == null)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("userGroup"));
                }
                groupIds.Add(groupId);
            }
        }

        // ===== VALIDATE USERNAME =====

        // Build tenant code prefix
        string prefix = "system";
        if (request.TenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (tenant != null)
                prefix = tenant.Code;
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

        var existingByEmail = await _adminRepository.GetByEmailAsync(request.Email, ct);
        if (existingByEmail != null && existingByEmail.TenantId == request.TenantId)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.email"] }]
            );
        }

        try
        {
            await _unitOfWork.BeginTransactionAsync(ct);

            // 2. Re-check admin quota inside the transaction
            if (request.TenantId.HasValue)
            {
                var quotaResult = await _quotaService.CanCreateAdminAsync(
                    request.TenantId.Value,
                    ct
                );
                if (quotaResult.IsFailure)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                    return Error.Validation(quotaResult.Error.Message);
                }
            }

            // ===== CREATE ADMIN =====

            var admin = new Identity.Domain.Entities.Admin
            {
                Id = Guid.NewGuid(),
                Username = username, // Already prefixed with tenant code
                PasswordHash = _passwordHasher.Hash(request.Password),
                FirstName = request.FirstName,
                LastName = request.LastName,
                PhoneNumber = request.PhoneNumber,
                Email = request.Email,
                Notes = request.Notes,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = request.TenantId,
                IsSuperAdmin = request.TenantId == null, // System admin if no tenant
                PasswordLastChanged = DateTime.UtcNow, // Track for password expiry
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

            await _adminRepository.AddAsync(admin, ct);
            await _unitOfWork.CommitTransactionAsync(ct);

            // Notify quota counter system of the new admin
            if (request.TenantId.HasValue)
                await _quotaService.OnResourceCreatedAsync(request.TenantId.Value, "admin", ct);

            return _idEncryption.Encrypt(admin.Id);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}
