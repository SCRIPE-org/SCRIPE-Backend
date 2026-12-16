using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Queries;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handles <see cref="UpsertTeamMemberCommand"/> with tenant isolation, branch operational scope,
/// cross-tenant administrator verification, temporal window checks, and self-lead escalation guards.
/// </summary>
public sealed class UpsertTeamMemberCommandHandler
    : IRequestHandler<UpsertTeamMemberCommand, Result<string>>
{
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamMembershipRepository _membershipRepository;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminReader? _adminReader;
    private readonly IDepartmentRepository? _departmentRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly ILogger<UpsertTeamMemberCommandHandler>? _logger;

    public UpsertTeamMemberCommandHandler(
        ITeamRepository teamRepository,
        ITeamMembershipRepository membershipRepository,
        IOrganizationCoreUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IAdminReader? adminReader = null,
        IDepartmentRepository? departmentRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        ILogger<UpsertTeamMemberCommandHandler>? logger = null
    )
    {
        _teamRepository = teamRepository;
        _membershipRepository = membershipRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _adminReader = adminReader;
        _departmentRepository = departmentRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(UpsertTeamMemberCommand request, CancellationToken ct)
    {
        var teamId = GetTeamMembersQueryHandler.ResolveGuid(request.TeamId, _idEncryption);
        var adminId = GetTeamMembersQueryHandler.ResolveGuid(request.AdminId, _idEncryption);
        if (!teamId.HasValue || !adminId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid team or admin identifier.");
        }

        Guid? staffId = null;
        if (!string.IsNullOrWhiteSpace(request.StaffMemberId))
        {
            staffId = GetTeamMembersQueryHandler.ResolveGuid(request.StaffMemberId, _idEncryption);
            if (!staffId.HasValue)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
            }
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

        if (_adminReader is not null)
        {
            var adminResult = await _adminReader.GetByIdAsync(
                team.TenantId.Value,
                adminId.Value,
                ct
            );
            if (!adminResult.IsSuccess)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "Target administrator was not found in this tenant."
                );
            }
        }

        if (
            request.IsLead
            && _currentUser.Id.HasValue
            && adminId.Value == _currentUser.Id.Value
            && !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("teams.manage")
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Assigning yourself as team lead requires teams.manage permission."
            );
        }

        var existing = await _membershipRepository.GetByTeamAndAdminAsync(
            team.Id,
            adminId.Value,
            ct
        );

        var effectiveValidFrom = request.ValidFromUtc ?? existing?.ValidFromUtc ?? DateTime.UtcNow;
        if (request.ValidToUtc.HasValue && request.ValidToUtc.Value <= effectiveValidFrom)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "ValidToUtc must be later than ValidFromUtc."
            );
        }

        if (existing is not null)
        {
            existing.IsLead = request.IsLead;
            existing.StaffMemberId = staffId;
            existing.ValidFromUtc = effectiveValidFrom;
            existing.ValidToUtc = request.ValidToUtc;
            existing.RevokedAtUtc = null;
            existing.IsActive = true;
            existing.RaiseScopeChangedEvent(isRevoked: false);
            _membershipRepository.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
            await TeamMembershipStampHelper.TryBumpOperationalScopeStampAsync(
                _scopeCacheStamp,
                adminId.Value,
                team.TenantId.Value,
                _logger
            );

            return _idEncryption.Encrypt(existing.Id);
        }

        var membership = new TeamMembership
        {
            Id = Guid.NewGuid(),
            TenantId = team.TenantId.Value,
            TeamId = team.Id,
            AdminId = adminId.Value,
            StaffMemberId = staffId,
            IsLead = request.IsLead,
            ValidFromUtc = effectiveValidFrom,
            ValidToUtc = request.ValidToUtc,
            IsActive = true,
        };
        membership.RaiseScopeChangedEvent(isRevoked: false);
        await _membershipRepository.AddAsync(membership, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        await TeamMembershipStampHelper.TryBumpOperationalScopeStampAsync(
            _scopeCacheStamp,
            adminId.Value,
            team.TenantId.Value,
            _logger
        );

        return _idEncryption.Encrypt(membership.Id);
    }
}
