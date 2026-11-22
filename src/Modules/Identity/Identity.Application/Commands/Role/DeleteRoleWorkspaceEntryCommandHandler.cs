using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Idempotently removes a single workspace's start-page policy from a mutable role,
/// enforcing OWASP tenant scope and priority hierarchy, auditing diffs, and bumping nav cache stamps.
/// </summary>
public sealed class DeleteRoleWorkspaceEntryCommandHandler
    : IRequestHandler<DeleteRoleWorkspaceEntryCommand, Result>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IRoleWorkspaceEntryPolicyRepository _rolePolicyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteRoleWorkspaceEntryCommandHandler"/>.
    /// </summary>
    public DeleteRoleWorkspaceEntryCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        IRoleWorkspaceEntryPolicyRepository rolePolicyRepository,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAuditService? auditService = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _workspaceRepository = workspaceRepository;
        _rolePolicyRepository = rolePolicyRepository;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _auditService = auditService;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Authorizes role mutation access and removes the active policy for <see cref="DeleteRoleWorkspaceEntryCommand.WorkspaceKey"/> if present.
    /// </summary>
    public async Task<Result> Handle(DeleteRoleWorkspaceEntryCommand request, CancellationToken ct)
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
        var normalizedKey = request.WorkspaceKey.Trim().ToLowerInvariant();
        var workspace = await _workspaceRepository.GetByKeyAsync(normalizedKey, ct);
        if (workspace is null)
            return Result.Success();

        var existing = await _rolePolicyRepository.GetAsync(role.Id, workspace.Id, ct);
        if (existing is null)
            return Result.Success();

        var oldPolicies = await _rolePolicyRepository.GetByRoleIdAsync(role.Id, ct);
        var oldSnapshot = RoleWorkspaceEntryPolicyHelper.BuildSnapshots(oldPolicies);

        _rolePolicyRepository.Remove(existing);
        role.AdvanceRowVersion();

        var commitError = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "The role record was modified by another operation. Please refresh and retry.",
            ct
        );
        if (commitError is not null)
            return commitError;

        var newSnapshot = oldSnapshot.Where(s => s.WorkspaceId != workspace.Id).ToList();

        await RoleWorkspaceEntryPolicyHelper.AuditPolicyDiffAsync(
            _auditService,
            _currentUser,
            role,
            "role.workspace_entries.deleted",
            oldSnapshot,
            newSnapshot,
            ct
        );

        await WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
            _navCacheStampService,
            role.TenantId,
            ct
        );

        return Result.Success();
    }
}
