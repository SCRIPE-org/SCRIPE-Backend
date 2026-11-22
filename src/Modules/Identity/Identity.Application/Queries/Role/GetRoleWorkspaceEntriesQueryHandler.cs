using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Retrieves the sparse per-workspace start-page policies configured on a single role,
/// enforcing tenant visibility scope and computing live staleness diagnostics.
/// </summary>
public sealed class GetRoleWorkspaceEntriesQueryHandler
    : IRequestHandler<GetRoleWorkspaceEntriesQuery, Result<List<RoleWorkspaceEntryPolicyDto>>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IRoleWorkspaceEntryPolicyRepository _rolePolicyRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly LandingTargetValidator? _landingTargetValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="GetRoleWorkspaceEntriesQueryHandler"/>.
    /// </summary>
    public GetRoleWorkspaceEntriesQueryHandler(
        IRoleRepository roleRepository,
        IRoleWorkspaceEntryPolicyRepository rolePolicyRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        LandingTargetValidator? landingTargetValidator = null
    )
    {
        _roleRepository = roleRepository;
        _rolePolicyRepository = rolePolicyRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _landingTargetValidator = landingTargetValidator;
    }

    /// <summary>
    /// Loads the authorized role and returns its active per-workspace start-page policies.
    /// </summary>
    public async Task<Result<List<RoleWorkspaceEntryPolicyDto>>> Handle(
        GetRoleWorkspaceEntriesQuery request,
        CancellationToken ct
    )
    {
        var roleResult = await RoleWorkspaceEntryPolicyHelper.LoadScopedRoleAsync(
            request.RoleId,
            _roleRepository,
            _dataScopeService,
            _idEncryption,
            _l,
            permissionCode: "roles.view",
            ct
        );
        if (roleResult.IsFailure)
            return roleResult.Error;

        var role = roleResult.Value;
        if (!_currentUser.HasPermissionForTenant("roles.view", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        var policies = await _rolePolicyRepository.GetByRoleIdAsync(role.Id, ct);
        var dtos = await RoleWorkspaceEntryPolicyHelper.MapToDtosAsync(
            policies,
            role,
            _landingTargetValidator,
            ct
        );

        return dtos;
    }
}
