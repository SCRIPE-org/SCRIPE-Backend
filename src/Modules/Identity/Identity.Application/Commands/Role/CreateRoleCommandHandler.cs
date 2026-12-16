using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for create role command
/// </summary>
public sealed partial class CreateRoleCommandHandler
    : IRequestHandler<CreateRoleCommand, Result<string>>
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
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly ICustomFieldRequiredFieldsQuery? _requiredFields;
    private readonly IRoleAuditService? _roleAuditService;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ISudoService? _sudoService;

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
        LandingTargetValidator? landingTargetValidator = null,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        ICustomFieldRequiredFieldsQuery? requiredFields = null,
        IRoleAuditService? roleAuditService = null,
        IAdminPermissionCache? permissionCache = null,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null,
        ISudoService? sudoService = null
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
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _requiredFields = requiredFields;
        _roleAuditService = roleAuditService;
        _permissionCache = permissionCache;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
        _sudoService = sudoService;
    }

    /// <summary>
    /// Handles the create role operation, including atomic validation and persistence of optional initial permissions.
    /// </summary>
    public async Task<Result<string>> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        // NOTE: code prefix logic is applied AFTER tenantId validation below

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
            if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId.Value))
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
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

        // Priority validation runs AFTER tenant/scope/permission gates to avoid leaking authority details.
        var priorityResult = await RolePriorityPolicyHelper.ValidateRequestedPriorityAsync(
            _adminRepository,
            _roleRepository,
            _currentUser,
            request.Priority,
            existingRolePriority: null,
            _l,
            ct
        );
        if (priorityResult.IsFailure)
            return priorityResult.Error;

        // ===== BUILD TENANT CODE PREFIX =====
        string prefix = "System";
        if (tenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ct);
            if (tenant == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            prefix = tenant.Code;
        }
        var rawCode = request.Code.Trim();
        var code = $"{prefix}_{rawCode}".ToUpperInvariant();
        if (
            rawCode.StartsWith("T_SCRIPE_", StringComparison.OrdinalIgnoreCase)
            || code.StartsWith("T_SCRIPE_", StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Role codes beginning with reserved prefix 'T_SCRIPE_' cannot be created manually."
            );
        }

        // Check for duplicate code AFTER prefix is applied, scoped explicitly to target tenantId
        if (await _roleRepository.CodeExistsAsync(code, tenantId, excludeId: null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("role"));
        }

        // Validate initial permissions (fail-closed + Sudo step-up) BEFORE landing check & persistence.
        var initialPermsResult = await ResolveAndAuthorizeInitialPermissionsAsync(
            request,
            tenantId,
            ct
        );
        if (initialPermsResult.IsFailure)
            return initialPermsResult.Error;
        var (validAssignments, initialPermissionCodes) = initialPermsResult.Value;

        var landingResult = _landingTargetValidator is not null
            ? await _landingTargetValidator.ValidateForRoleAsync(
                request.DefaultLandingTarget,
                request.IsLandingEnforced,
                tenantId,
                rolePermissionCodes: initialPermissionCodes,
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

        // ===== QUOTA CHECK + CREATE ROLE (+ INITIAL PERMISSIONS IN SAME TX) =====
        var createdRoleId = Guid.NewGuid();
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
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
                    Id = createdRoleId,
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

                if (validAssignments.Count > 0)
                {
                    var rolePermissions =
                        RolePermissionAssignmentValidator.BuildRolePermissionEntities(
                            role.Id,
                            validAssignments
                        );
                    await _roleRepository.AddPermissionsDirectAsync(
                        rolePermissions,
                        cancellationToken
                    );
                }

                return _idEncryption.Encrypt(role.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        if (tenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(tenantId.Value, "role", ct);

        await PublishInitialPermissionSideEffectsAsync(
            createdRoleId,
            tenantId,
            validAssignments,
            ct
        );

        return txResult;
    }
}
