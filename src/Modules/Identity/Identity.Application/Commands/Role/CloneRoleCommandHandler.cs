using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Executes the business operations for processing the <see cref="CloneRoleCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed partial class CloneRoleCommandHandler
    : IRequestHandler<CloneRoleCommand, Result<Guid>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IAdminRepository? _adminRepository;
    private readonly ITenantQuotaService? _quotaService;
    private readonly IDataScopeService? _dataScopeService;
    private readonly LandingTargetValidator? _landingTargetValidator;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IIdentityUnitOfWork? _unitOfWork;

    /// <summary>
    /// Initializes a new instance of <see cref="CloneRoleCommandHandler"/> class.
    /// </summary>
    public CloneRoleCommandHandler(
        IRoleRepository roleRepository,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAdminRepository? adminRepository = null,
        ITenantQuotaService? quotaService = null,
        IDataScopeService? dataScopeService = null,
        LandingTargetValidator? landingTargetValidator = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IIdentityUnitOfWork? unitOfWork = null
    )
    {
        _roleRepository = roleRepository;
        _currentUser = currentUser;
        _l = localizer;
        _adminRepository = adminRepository;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _landingTargetValidator = landingTargetValidator;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Handles the clone role operation.
    /// </summary>
    public async Task<Result<Guid>> Handle(CloneRoleCommand request, CancellationToken ct)
    {
        // 1. Load source role with permissions
        var sourceRole = await _roleRepository.GetWithPermissionsAsync(request.SourceRoleId, ct);
        if (sourceRole == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (!_currentUser.HasPermissionForTenant("roles.create", sourceRole.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (_dataScopeService != null)
        {
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "roles.create",
                ct
            );
            if (
                accessibleTenantIds != null
                && (
                    !sourceRole.TenantId.HasValue
                    || !accessibleTenantIds.Contains(sourceRole.TenantId.Value)
                )
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }
        }

        var isSystemProtected = _currentUser.IsSystemProtectedAdmin;
        if (sourceRole.IsSystem && !sourceRole.TenantId.HasValue && !isSystemProtected)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (_quotaService != null && sourceRole.TenantId.HasValue)
        {
            var quotaResult = await _quotaService.CanCreateRoleAsync(sourceRole.TenantId.Value, ct);
            if (!quotaResult.IsSuccess)
                return quotaResult.Error;
        }

        var targetPriority = sourceRole.Priority + 1;
        if (!isSystemProtected && _adminRepository != null && _currentUser.Id.HasValue)
        {
            var now = DateTime.UtcNow;
            var caller = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (caller != null)
            {
                var callerMinPriority = caller
                    .AdminRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && ar.Role != null
                        && !ar.Role.IsDeleted
                    )
                    .Select(ar => ar.Role!.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();
                if (sourceRole.Priority < callerMinPriority)
                {
                    return AccountScopePolicyHelper.Forbidden(
                        _l,
                        ErrorCodes.RoleInsufficientPriority,
                        "role.insufficientPriority"
                    );
                }

                targetPriority = Math.Max(sourceRole.Priority + 1, callerMinPriority + 1);
            }
        }

        // 2. Generate unique code
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var newCode = $"{sourceRole.Code}_CLONE_{timestamp}";

        // Ensure uniqueness (extremely unlikely collision, but belt-and-suspenders)
        if (
            await _roleRepository.CodeExistsAsync(newCode, sourceRole.TenantId, excludeId: null, ct)
        )
            newCode = $"{sourceRole.Code}_CLONE_{timestamp}_{Guid.NewGuid().ToString("N")[..6]}";

        // 3. Filter permissions — cloner only copies permissions they also have, preserving scope & FLS bounds
        var clonerPermissions = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var sourceRolePermissions = sourceRole
            .RolePermissions.Where(rp => !rp.IsDeleted && rp.Permission != null)
            .Where(rp =>
                !(sourceRole.TenantId.HasValue && rp.Permission!.PlatformOnly)
                && (
                    isSystemProtected
                    || clonerPermissions.Contains(
                        $"{rp.Permission!.Resource}.{rp.Permission!.Action}"
                    )
                )
            )
            .ToList();

        var clonedPermissionCodes = sourceRolePermissions
            .Select(rp => $"{rp.Permission!.Resource}.{rp.Permission!.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string? clonedLandingTarget = null;
        var clonedLandingEnforced = false;
        if (
            !sourceRole.IsTenantSuperAdmin
            && !string.IsNullOrWhiteSpace(sourceRole.DefaultLandingTarget)
        )
        {
            var landingValidation = _landingTargetValidator is not null
                ? await _landingTargetValidator.ValidateForRoleAsync(
                    sourceRole.DefaultLandingTarget,
                    sourceRole.IsLandingEnforced,
                    sourceRole.TenantId,
                    clonedPermissionCodes,
                    isSystemRole: false,
                    ct
                )
                : LandingTargetValidator.ValidateSyntaxAndEnforcementOnly(
                    sourceRole.DefaultLandingTarget,
                    sourceRole.IsLandingEnforced,
                    _l
                );
            if (landingValidation.IsSuccess)
            {
                clonedLandingTarget = landingValidation.Value;
                clonedLandingEnforced = sourceRole.IsLandingEnforced;
            }
        }

        // 4. Create new role
        var newRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Code = newCode,
            DescriptionEn = request.DescriptionEn ?? sourceRole.DescriptionEn,
            DescriptionAr = request.DescriptionAr ?? sourceRole.DescriptionAr,
            TenantId = sourceRole.TenantId, // Same tenant scope
            IsSystem = false,
            IsDeletable = true,
            IsPermissionLocked = false,
            IsTenantSuperAdmin = false,
            IsDefaultRole = false,
            Priority = targetPriority,
            DefaultLandingTarget = clonedLandingTarget,
            IsLandingEnforced = clonedLandingEnforced,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _roleRepository.AddAsync(newRole, ct);

        // 5. Copy permissions with caller-bounded ScopeOverride and additive RestrictedFieldsJson
        if (sourceRolePermissions.Count > 0)
        {
            var rolePermissions = sourceRolePermissions.Select(rp =>
            {
                var permCode = $"{rp.Permission!.Resource}.{rp.Permission!.Action}";
                var scopeOverride = rp.ScopeOverride;
                if (!isSystemProtected)
                {
                    if (
                        !string.IsNullOrWhiteSpace(scopeOverride)
                        && AccountScopePolicyHelper.ScopeRank(scopeOverride) >= 3
                    )
                    {
                        scopeOverride = "own_tenant";
                    }
                    if (_currentUser.PermissionScopes.TryGetValue(permCode, out var callerScope))
                    {
                        if (
                            string.IsNullOrWhiteSpace(scopeOverride)
                            || AccountScopePolicyHelper.ScopeRank(scopeOverride)
                                > AccountScopePolicyHelper.ScopeRank(callerScope)
                        )
                        {
                            scopeOverride = callerScope;
                        }
                    }
                }

                var mergedRestrictions = AccountScopePolicyHelper.ParseStringListJson(
                    rp.RestrictedFieldsJson
                );
                if (!isSystemProtected)
                {
                    var callerRestricted = _currentUser
                        .RestrictedFields.Where(kv =>
                            string.Equals(
                                kv.Key,
                                rp.Permission.Resource,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        .SelectMany(kv => kv.Value);
                    mergedRestrictions = mergedRestrictions
                        .Concat(callerRestricted)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }

                return new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = newRole.Id,
                    PermissionId = rp.PermissionId,
                    ScopeOverride = scopeOverride,
                    RestrictedFieldsJson =
                        mergedRestrictions.Count > 0
                            ? JsonSerializer.Serialize(mergedRestrictions)
                            : null,
                    IsActive = true,
                };
            });

            await _roleRepository.AddPermissionsDirectAsync(rolePermissions, ct);
        }

        await CloneWorkspaceEntryPoliciesAsync(sourceRole, newRole, clonedPermissionCodes, ct);

        if (_unitOfWork is not null)
            await _unitOfWork.SaveChangesAsync(ct);

        if (_quotaService != null && newRole.TenantId.HasValue)
        {
            await _quotaService.OnResourceCreatedAsync(newRole.TenantId.Value, "roles", ct);
        }

        return newRole.Id;
    }
}
