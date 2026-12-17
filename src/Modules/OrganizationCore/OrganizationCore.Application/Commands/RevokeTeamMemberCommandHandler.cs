using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Queries;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handles <see cref="RevokeTeamMemberCommand"/> with tenant isolation and branch operational scope guards.
/// </summary>
public sealed class RevokeTeamMemberCommandHandler
    : IRequestHandler<RevokeTeamMemberCommand, Result>
{
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamMembershipRepository _membershipRepository;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDepartmentRepository? _departmentRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly ILogger<RevokeTeamMemberCommandHandler>? _logger;

    public RevokeTeamMemberCommandHandler(
        ITeamRepository teamRepository,
        ITeamMembershipRepository membershipRepository,
        IOrganizationCoreUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDepartmentRepository? departmentRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        ILogger<RevokeTeamMemberCommandHandler>? logger = null
    )
    {
        _teamRepository = teamRepository;
        _membershipRepository = membershipRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _departmentRepository = departmentRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
        _logger = logger;
    }

    public async Task<Result> Handle(RevokeTeamMemberCommand request, CancellationToken ct)
    {
        var teamId = GetTeamMembersQueryHandler.ResolveGuid(request.TeamId, _idEncryption);
        var adminId = GetTeamMembersQueryHandler.ResolveGuid(request.AdminId, _idEncryption);
        if (!teamId.HasValue || !adminId.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team membership not found.");
        }

        var team = await _teamRepository.GetByIdAsync(teamId.Value, ct);
        if (
            team is null
            || !team.TenantId.HasValue
            || !_currentUser.HasPermissionForTenant("teams.update", team.TenantId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team not found.");
        }

        if (
            _departmentRepository is not null
            && _scopeResolver is not null
            && team.DepartmentId != Guid.Empty
        )
        {
            var department = await _departmentRepository.GetByIdAsync(team.DepartmentId, ct);
            if (
                department is not null
                && !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    department.BranchId,
                    ct,
                    team.TenantId.Value
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Access denied to the branch owning this team."
                );
            }
        }

        var existing = await _membershipRepository.GetByTeamAndAdminAsync(
            team.Id,
            adminId.Value,
            ct
        );
        if (existing is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team membership not found.");
        }

        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.IsActive = false;
        existing.RaiseScopeChangedEvent(isRevoked: true);
        _membershipRepository.Update(existing);
        await _unitOfWork.SaveChangesAsync(ct);
        await TeamMembershipStampHelper.TryBumpOperationalScopeStampAsync(
            _scopeCacheStamp,
            adminId.Value,
            team.TenantId.Value,
            _logger
        );

        return Result.Success();
    }
}
