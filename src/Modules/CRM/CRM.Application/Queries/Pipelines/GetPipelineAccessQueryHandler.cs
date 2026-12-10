using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Pipelines;

public sealed class GetPipelineAccessQueryHandler
    : IRequestHandler<GetPipelineAccessQuery, Result<IReadOnlyList<CrmPipelineAccessDto>>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmPipelineAccessRepository _accessRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmTenantUserLookupReader? _userLookupReader;
    private readonly ICrmTenantTeamLookupReader? _teamLookupReader;

    public GetPipelineAccessQueryHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmPipelineAccessRepository accessRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? userLookupReader = null,
        ICrmTenantTeamLookupReader? teamLookupReader = null
    )
    {
        _pipelineRepository = pipelineRepository;
        _accessRepository = accessRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<IReadOnlyList<CrmPipelineAccessDto>>> Handle(
        GetPipelineAccessQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );

        var pipeline = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            request.PipelineIdOrCode,
            ct
        );
        if (pipeline is null || pipeline.IsDeleted || pipeline.TenantId != tenantId.Value)
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", "Pipeline was not found.");

        if (!await CanManagePipelineAclAsync(tenantId.Value, callerUserId.Value, pipeline.Id, ct))
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "You do not have permission to view pipeline access control."
            );

        var entries = await _accessRepository.GetByPipelineAsync(tenantId.Value, pipeline.Id, ct);

        var userIds = entries
            .Where(e => string.Equals(e.PrincipalKind, "User", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.PrincipalId)
            .Distinct()
            .ToList();
        var teamIds = entries
            .Where(e => string.Equals(e.PrincipalKind, "Team", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.PrincipalId)
            .Distinct()
            .ToList();

        var userNames =
            _userLookupReader is not null && userIds.Count > 0
                ? await _userLookupReader.GetUserDisplayNamesAsync(tenantId.Value, userIds, ct)
                : new Dictionary<Guid, string>();
        var teamNames =
            _teamLookupReader is not null && teamIds.Count > 0
                ? await _teamLookupReader.GetTeamDisplayNamesAsync(tenantId.Value, teamIds, ct)
                : new Dictionary<Guid, string>();

        var teamCandidates =
            _teamLookupReader is not null && teamIds.Count > 0
                ? (
                    await _teamLookupReader.SearchActiveTeamsAsync(tenantId.Value, null, 200, ct)
                ).ToDictionary(t => t.Id, t => t.PrimaryRoleOrDepartment)
                : new Dictionary<Guid, string?>();
        var userCandidates =
            _userLookupReader is not null && userIds.Count > 0
                ? (
                    await _userLookupReader.SearchActiveUsersAsync(tenantId.Value, null, 200, ct)
                ).ToDictionary(u => u.Id, u => u.PrimaryRoleOrDepartment)
                : new Dictionary<Guid, string?>();

        IReadOnlyList<CrmPipelineAccessDto> dtos = entries
            .Select(e =>
            {
                var isTeam = string.Equals(
                    e.PrincipalKind,
                    "Team",
                    StringComparison.OrdinalIgnoreCase
                );
                string? displayName = isTeam
                    ? teamNames.GetValueOrDefault(e.PrincipalId)
                    : userNames.GetValueOrDefault(e.PrincipalId);
                string? subtitle = isTeam
                    ? teamCandidates.GetValueOrDefault(e.PrincipalId) ?? "Organizational Team"
                    : userCandidates.GetValueOrDefault(e.PrincipalId) ?? "Tenant Member";

                return new CrmPipelineAccessDto(
                    Id: _idEncryption.Encrypt(e.Id),
                    PipelineId: _idEncryption.Encrypt(e.PipelineId),
                    PrincipalKind: e.PrincipalKind,
                    PrincipalId: _idEncryption.Encrypt(e.PrincipalId),
                    PrincipalDisplayName: displayName,
                    AccessLevel: e.AccessLevel.ToString(),
                    GrantedByUserId: _idEncryption.Encrypt(e.GrantedByUserId),
                    GrantedAtUtc: e.GrantedAtUtc,
                    ExpiresAtUtc: e.ExpiresAtUtc,
                    RowVersion: e.RowVersion is { Length: > 0 }
                        ? Convert.ToBase64String(e.RowVersion)
                        : string.Empty,
                    PrincipalSubtitle: subtitle
                );
            })
            .ToList();

        return Result.Success(dtos);
    }

    private async Task<bool> CanManagePipelineAclAsync(
        Guid tenantId,
        Guid callerUserId,
        Guid pipelineId,
        CancellationToken ct
    )
    {
        if (
            _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("crm.pipelines.manage")
            || _currentUser.HasPermission("crm.pipelines.restricted.override")
        )
        {
            return true;
        }

        var grants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );
        return grants.ManagedPipelineIds is not null
            && grants.ManagedPipelineIds.Contains(pipelineId);
    }
}
