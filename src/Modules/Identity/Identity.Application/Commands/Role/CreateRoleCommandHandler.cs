using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for create role command
/// </summary>
public sealed class CreateRoleCommandHandler : IRequestHandler<CreateRoleCommand, Result<string>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly LandingTargetValidator? _landingTargetValidator;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateRoleCommandHandler"/> class.
    /// </summary>
    public CreateRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        LandingTargetValidator? landingTargetValidator = null
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
        _landingTargetValidator = landingTargetValidator;
    }

    /// <summary>
    /// Handles the create role operation.
    /// </summary>
    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        // NOTE: code prefix logic is applied AFTER tenantId validation below

        // Priority validation: user cannot create roles with higher priority (lower number) than their own
        if (_currentUser.Id.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (admin != null && admin.AdminRoles.Any())
            {
                var userMinPriority = admin
                    .AdminRoles.Where(ar => ar.Role != null)
                    .Select(ar => ar.Role!.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();

                if (request.Priority < userMinPriority)
                {
                    return Error.Validation(
                        ErrorCodes.RoleInsufficientPriority,
                        _l[
                            "role.insufficientPriority",
                            new { priority = request.Priority, minPriority = userMinPriority }
                        ]
                    );
                }
            }
        }

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!tenantId.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            // Validate Data Scope
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "roles.create",
                ct
            );
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(tenantId.Value))
                {
                    // Disguise as validation issue or not found
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                    );
                }
            }
        }
        else
        {
            // Trying to create a GLOBAL role (TenantId = null)
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "roles.create",
                ct
            );
            if (accessibleTenantIds != null)
            {
                // Tenant-scope violation, not a role-priority one: this admin is
                // restricted to specific tenants and global roles have no tenant.
                return Error.Validation(
                    ErrorCodes.TenantAccessDenied,
                    _l["role.insufficientPermissions"]
                );
            }
        }

        if (!_currentUser.HasPermissionForTenant("roles.create", tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // ===== BUILD TENANT CODE PREFIX =====
        string prefix = "System";
        if (tenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ct);
            if (tenant != null)
                prefix = tenant.Code;
        }
        var code = $"{prefix}_{request.Code}".ToUpperInvariant();

        // Check for duplicate code AFTER prefix is applied, scoped explicitly to target tenantId
        if (await _roleRepository.CodeExistsAsync(code, tenantId, excludeId: null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("role"));
        }

        var landingResult =
            _landingTargetValidator is not null
                ? await _landingTargetValidator.ValidateForRoleAsync(
                    request.DefaultLandingTarget,
                    request.IsLandingEnforced,
                    tenantId,
                    rolePermissionCodes: null,
                    isSystemRole: false,
                    ct
                )
                : LandingTargetValidator.ValidateSyntaxAndEnforcementOnly(
                    request.DefaultLandingTarget,
                    request.IsLandingEnforced,
                    _l
                );
        if (landingResult.IsFailure)
            return landingResult.Error;
        var normalizedLandingTarget = landingResult.Value;

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                // Check role quota inside transaction
                if (tenantId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateRoleAsync(
                        tenantId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        return Error.Validation(quotaResult.Error.Message);
                    }
                }

                var role = new Identity.Domain.Entities.Role
                {
                    Id = Guid.NewGuid(),
                    NameEn = request.NameEn,
                    NameAr = request.NameAr,
                    Code = code,
                    DescriptionEn = request.DescriptionEn,
                    DescriptionAr = request.DescriptionAr,
                    TenantId = tenantId,
                    Priority = request.Priority,
                    DefaultLandingTarget = normalizedLandingTarget,
                    IsLandingEnforced = request.IsLandingEnforced,
                    IsActive = true,
                    IsSystem = false,
                    CreatedAt = DateTime.UtcNow,
                };

                await _roleRepository.AddAsync(role, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return _idEncryption.Encrypt(role.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        // Notify quota counter system of the new role (outside transaction, after commit)
        if (tenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(tenantId.Value, "role", ct);

        return txResult;
    }
}
