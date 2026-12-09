using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

public sealed record GetTeamMembersQuery(string TeamId)
    : IQuery<Result<IReadOnlyList<TeamMemberResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

public sealed class GetTeamMembersQueryHandler
    : IRequestHandler<GetTeamMembersQuery, Result<IReadOnlyList<TeamMemberResponse>>>
{
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamMembershipRepository _membershipRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetTeamMembersQueryHandler(
        ITeamRepository teamRepository,
        ITeamMembershipRepository membershipRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _teamRepository = teamRepository;
        _membershipRepository = membershipRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<TeamMemberResponse>>> Handle(
        GetTeamMembersQuery request,
        CancellationToken ct
    )
    {
        var teamId = ResolveGuid(request.TeamId, _idEncryption);
        if (!teamId.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team not found.");
        }

        var team = await _teamRepository.GetByIdAsync(teamId.Value, ct);
        if (team is null || !_currentUser.HasPermissionForTenant("teams.view", team.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, "Team not found.");
        }

        var members = await _membershipRepository.GetByTeamIdAsync(team.Id, ct);
        var result = members
            .Select(m => new TeamMemberResponse(
                _idEncryption.Encrypt(m.Id),
                _idEncryption.Encrypt(m.TeamId),
                _idEncryption.Encrypt(m.AdminId),
                m.StaffMemberId.HasValue ? _idEncryption.Encrypt(m.StaffMemberId.Value) : null,
                m.IsLead,
                m.ValidFromUtc,
                m.ValidToUtc,
                m.IsActive && m.RevokedAtUtc == null
            ))
            .ToList();

        return Result.Success<IReadOnlyList<TeamMemberResponse>>(result);
    }

    internal static Guid? ResolveGuid(string? raw, IIdEncryptionService idEncryption)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (Guid.TryParse(raw.Trim(), out var direct) && direct != Guid.Empty)
        {
            return direct;
        }

        var decrypted = idEncryption.TryDecrypt(raw.Trim());
        return decrypted.HasValue && decrypted.Value != Guid.Empty ? decrypted.Value : null;
    }
}
