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
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        ITenantPasswordValidator passwordValidator,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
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
        // ===== VALIDATE ROLES =====

        // Must have at least one role
        if (request.RoleIds == null || request.RoleIds.Count == 0)
        {
            return Error.Validation(
                ErrorCodes.Required,
                _l["validation.listEmpty", new { field = _l.Entity("role") }]
            );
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

            // 2. Check admin quota
            var quotaResult = await _quotaService.CanCreateAdminAsync(request.TenantId.Value, ct);
            if (quotaResult.IsFailure)
            {
                return Error.Validation(quotaResult.Error.Message);
            }
        }

        // ===== VALIDATE ALL ROLES EXIST =====

        var roleIds = new List<Guid>();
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
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
        }

        await _adminRepository.AddAsync(admin, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(admin.Id);
    }
}
