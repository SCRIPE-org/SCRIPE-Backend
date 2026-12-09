using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

public sealed record UpsertTeamMemberCommand(
    string TeamId,
    string AdminId,
    string? StaffMemberId = null,
    bool IsLead = false,
    DateTime? ValidFromUtc = null,
    DateTime? ValidToUtc = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}

public sealed record RevokeTeamMemberCommand(string TeamId, string AdminId)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}

public sealed class UpsertTeamMemberCommandHandler
    : IRequestHandler<UpsertTeamMemberCommand, Result<string>>
{
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamMembershipRepository _membershipRepository;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public UpsertTeamMemberCommandHandler(
        ITeamRepository teamRepository,
        ITeamMembershipRepository membershipRepository,
        IOrganizationCoreUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _teamRepository = teamRepository;
        _membershipRepository = membershipRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(UpsertTeamMemberCommand request, CancellationToken ct)
    {
        var teamId = GetTeamMembersQueryHandler.ResolveGuid(request.TeamId, _idEncryption);
        var adminId = GetTeamMembersQueryHandler.ResolveGuid(request.AdminId, _idEncryption);
        if (!teamId.HasValue || !adminId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid team or admin identifier.");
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

        var staffId = string.IsNullOrWhiteSpace(request.StaffMemberId)
            ? null
            : GetTeamMembersQueryHandler.ResolveGuid(request.StaffMemberId, _idEncryption);

        var existing = await _membershipRepository.GetByTeamAndAdminAsync(
            team.Id,
            adminId.Value,
            ct
        );
        if (existing is not null)
        {
            existing.IsLead = request.IsLead;
            existing.StaffMemberId = staffId;
            existing.ValidFromUtc = request.ValidFromUtc ?? existing.ValidFromUtc;
            existing.ValidToUtc = request.ValidToUtc;
            existing.RevokedAtUtc = null;
            existing.IsActive = true;
            _membershipRepository.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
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
            ValidFromUtc = request.ValidFromUtc ?? DateTime.UtcNow,
            ValidToUtc = request.ValidToUtc,
            IsActive = true,
        };
        await _membershipRepository.AddAsync(membership, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(membership.Id);
    }
}

public sealed class RevokeTeamMemberCommandHandler : IRequestHandler<RevokeTeamMemberCommand, Result>
{
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamMembershipRepository _membershipRepository;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public RevokeTeamMemberCommandHandler(
        ITeamRepository teamRepository,
        ITeamMembershipRepository membershipRepository,
        IOrganizationCoreUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _teamRepository = teamRepository;
        _membershipRepository = membershipRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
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
        if (team is null || !_currentUser.HasPermissionForTenant("teams.update", team.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team not found.");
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
        _membershipRepository.Update(existing);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
