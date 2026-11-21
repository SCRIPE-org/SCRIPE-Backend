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
/// Handler for UpdateRoleCommand
/// </summary>
public sealed class UpdateRoleCommandHandler : IRequestHandler<UpdateRoleCommand, Result>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly LandingTargetValidator? _landingTargetValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateRoleCommandHandler"/>.
    /// </summary>
    public UpdateRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        LandingTargetValidator? landingTargetValidator = null
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
        _landingTargetValidator = landingTargetValidator;
    }

    /// <summary>
    /// Updates bilingual metadata and priority for a non-system role.
    /// </summary>
    public async Task<Result> Handle(UpdateRoleCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }
        var id = idDecrypted.Value;

        var role =
            await _roleRepository.GetWithPermissionsAsync(id, ct)
            ?? await _roleRepository.GetByIdAsync(id, ct)
            ?? await _roleRepository.GetByIdIgnoringFiltersAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && role.RowVersion is { Length: > 0 }
            && !role.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The role record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (!_currentUser.HasPermissionForTenant("roles.update", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (role.IsSystem)
        {
            return Error.Validation(ErrorCodes.RoleSystemProtected, _l["role.cannotModifySystem"]);
        }

        // Priority validation: user cannot modify a role at or above their own best priority,
        // nor raise a role's priority above (lower number than) their own.
        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _currentUser.Id.HasValue
        )
        {
            var now = DateTime.UtcNow;
            var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (admin != null)
            {
                var userMinPriority = admin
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

                if (role.Priority <= userMinPriority)
                {
                    return AccountScopePolicyHelper.Forbidden(
                        _l,
                        ErrorCodes.RoleInsufficientPriority,
                        "role.insufficientPriority"
                    );
                }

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

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            // If role is global (TenantId is null), typically only super admins (accessibleTenantIds == null) can edit.
            // Or if I have access to "all", but accessibleTenantIds != null means I am restricted.
            if (!role.TenantId.HasValue)
            {
                // I am restricted, but role is global. Can I edit global roles?
                // Usually NO, unless I am Super Admin.
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }
        }

        var existingPermissionCodes = role
            .RolePermissions.Where(rp =>
                !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted
            )
            .Select(rp => $"{rp.Permission!.Resource}.{rp.Permission!.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        IReadOnlySet<string>? rolePermissionCodes =
            existingPermissionCodes.Count > 0 ? existingPermissionCodes : null;

        var landingResult =
            _landingTargetValidator is not null
                ? await _landingTargetValidator.ValidateForRoleAsync(
                    request.DefaultLandingTarget,
                    request.IsLandingEnforced,
                    role.TenantId,
                    rolePermissionCodes: rolePermissionCodes,
                    isSystemRole: role.IsSystem,
                    ct
                )
                : LandingTargetValidator.ValidateSyntaxAndEnforcementOnly(
                    request.DefaultLandingTarget,
                    request.IsLandingEnforced,
                    _l
                );
        if (landingResult.IsFailure)
            return landingResult.Error;

        role.NameEn = request.NameEn;
        role.NameAr = request.NameAr;
        role.DescriptionEn = request.DescriptionEn;
        role.DescriptionAr = request.DescriptionAr;
        role.Priority = request.Priority;
        role.DefaultLandingTarget = landingResult.Value;
        role.IsLandingEnforced = request.IsLandingEnforced;
        role.AdvanceRowVersion();

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The role record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
