using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Atomically replaces the sparse per-workspace start-page policies configured on a mutable role,
/// enforcing OWASP scope/priority checks before concurrency, validating against live RBAC/scope rules,
/// recording audit diffs, and bumping role-scoped navigation cache stamps.
/// </summary>
public sealed class UpsertRoleWorkspaceEntriesCommandHandler
    : IRequestHandler<UpsertRoleWorkspaceEntriesCommand, Result<List<RoleWorkspaceEntryPolicyDto>>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleWorkspaceEntryPolicyRepository _rolePolicyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly LandingTargetValidator _landingTargetValidator;
    private readonly IAuditService? _auditService;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="UpsertRoleWorkspaceEntriesCommandHandler"/>.
    /// </summary>
    public UpsertRoleWorkspaceEntriesCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IRoleWorkspaceEntryPolicyRepository rolePolicyRepository,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        LandingTargetValidator landingTargetValidator,
        IAuditService? auditService = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _rolePolicyRepository = rolePolicyRepository;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _landingTargetValidator = landingTargetValidator;
        _auditService = auditService;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Validates and atomically replaces all workspace entry policies for the target role.
    /// </summary>
    public async Task<Result<List<RoleWorkspaceEntryPolicyDto>>> Handle(
        UpsertRoleWorkspaceEntriesCommand request,
        CancellationToken ct
    )
    {
        var roleResult = await RoleWorkspaceEntryPolicyHelper.LoadScopedRoleAsync(
            request.RoleId,
            _roleRepository,
            _dataScopeService,
            _idEncryption,
            _l,
            permissionCode: "roles.update",
            ct
        );
        if (roleResult.IsFailure)
            return roleResult.Error;

        var role = roleResult.Value;
        if (!_currentUser.HasPermissionForTenant("roles.update", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (role.IsSystem)
            return Error.Validation(ErrorCodes.RoleSystemProtected, _l["role.cannotModifySystem"]);

        if (
            await RoleWorkspaceEntryPolicyHelper.ExceedsCallerPriorityAsync(
                role,
                _currentUser.Id,
                _currentUser.IsSystemProtectedAdmin,
                _adminRepository,
                ct
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.RoleInsufficientPriority,
                _l["role.insufficientPriority"]
            );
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

        var rolePermissionCodes = RoleWorkspaceEntryPolicyHelper.ExtractPermissionCodes(role);
        var validated = new List<(
            WorkspaceEntity Workspace,
            MenuItem MenuItem,
            string Target,
            bool IsEnforced
        )>(request.Policies.Count);

        foreach (var item in request.Policies)
        {
            var check = await _landingTargetValidator.ValidateWorkspaceEntryForRoleAsync(
                item.WorkspaceKey,
                item.Target,
                role.TenantId,
                rolePermissionCodes,
                role.IsSystem,
                ct
            );
            if (check.IsFailure)
                return check.Error;

            var (workspace, menuItem, normalizedTarget) = check.Value;
            validated.Add((workspace, menuItem, normalizedTarget, item.IsEnforced));
        }

        var previousActive = await _rolePolicyRepository.GetByRoleIdAsync(role.Id, ct);
        var oldSnapshot = RoleWorkspaceEntryPolicyHelper.BuildSnapshots(previousActive);

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<
            Result<List<RoleWorkspaceEntryPolicyDto>>
        >(
            async innerCt =>
            {
                var existingAll = await _rolePolicyRepository.GetByRoleIdIncludingDeletedAsync(
                    role.Id,
                    innerCt
                );
                var existingByWorkspaceId = existingAll.ToDictionary(p => p.WorkspaceId);
                var desiredByWorkspaceId = validated.ToDictionary(v => v.Workspace.Id);

                var mutated = false;

                foreach (var existing in existingAll)
                {
                    if (
                        !existing.IsDeleted
                        && !desiredByWorkspaceId.ContainsKey(existing.WorkspaceId)
                    )
                    {
                        _rolePolicyRepository.Remove(existing);
                        mutated = true;
                    }
                }

                foreach (var (workspace, menuItem, _, isEnforced) in validated)
                {
                    if (existingByWorkspaceId.TryGetValue(workspace.Id, out var existing))
                    {
                        if (existing.IsDeleted)
                        {
                            existing.Reactivate(menuItem.Id, isEnforced);
                            mutated = true;
                        }
                        else if (
                            existing.MenuItemId != menuItem.Id
                            || existing.IsEnforced != isEnforced
                        )
                        {
                            existing.Update(menuItem.Id, isEnforced);
                            mutated = true;
                        }
                    }
                    else
                    {
                        var created = RoleWorkspaceEntryPolicy.Create(
                            role.Id,
                            workspace.Id,
                            menuItem.Id,
                            isEnforced
                        );
                        await _rolePolicyRepository.AddAsync(created, innerCt);
                        mutated = true;
                    }
                }

                if (mutated)
                {
                    role.AdvanceRowVersion();
                    var commitError = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
                        _unitOfWork,
                        "The role workspace entry policies were modified concurrently. Please refresh and retry.",
                        innerCt
                    );
                    if (commitError is not null)
                        return commitError;
                }

                var resultDtos = validated
                    .OrderBy(v => v.Workspace.SortOrder)
                    .ThenBy(v => v.Workspace.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(v => new RoleWorkspaceEntryPolicyDto(
                        WorkspaceKey: v.Workspace.Key,
                        Target: v.Target,
                        MenuItemSlug: v.MenuItem.Slug,
                        MenuItemNameEn: v.MenuItem.NameEn,
                        MenuItemNameAr: v.MenuItem.NameAr,
                        Route: v.MenuItem.Href ?? string.Empty,
                        IsEnforced: v.IsEnforced,
                        IsStale: false
                    ))
                    .ToList();

                return Result.Success(resultDtos);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult.Error;

        var newSnapshot = validated
            .OrderBy(v => v.Workspace.Id)
            .Select(v => new RoleWorkspaceEntryPolicyHelper.PolicyAuditSnapshot(
                v.Workspace.Id,
                v.Workspace.Key,
                v.MenuItem.Id,
                v.MenuItem.Slug,
                v.IsEnforced
            ))
            .ToList();

        if (!oldSnapshot.SequenceEqual(newSnapshot))
        {
            await RoleWorkspaceEntryPolicyHelper.AuditPolicyDiffAsync(
                _auditService,
                _currentUser,
                role,
                "role.workspace_entries.updated",
                oldSnapshot,
                newSnapshot,
                ct
            );

            await WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
                _navCacheStampService,
                role.TenantId,
                ct
            );
        }

        return txResult;
    }
}
