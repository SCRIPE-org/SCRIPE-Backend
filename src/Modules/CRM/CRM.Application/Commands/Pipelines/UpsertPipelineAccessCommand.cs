using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Grants or updates a user or team's ACL entry on a CRM pipeline.
/// </summary>
public sealed record UpsertPipelineAccessCommand(
    string PipelineIdOrCode,
    string PrincipalKind,
    string PrincipalId,
    string AccessLevel,
    DateTime? ExpiresAtUtc = null,
    string? IdempotencyKey = null
) : ICommand<CrmPipelineAccessDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

public sealed class UpsertPipelineAccessCommandHandler
    : IRequestHandler<UpsertPipelineAccessCommand, Result<CrmPipelineAccessDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmPipelineAccessRepository _accessRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmTenantUserLookupReader? _userLookupReader;
    private readonly ICrmTenantTeamLookupReader? _teamLookupReader;

    public UpsertPipelineAccessCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmPipelineAccessRepository accessRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? userLookupReader = null,
        ICrmTenantTeamLookupReader? teamLookupReader = null
    )
    {
        _pipelineRepository = pipelineRepository;
        _accessRepository = accessRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<CrmPipelineAccessDto>> Handle(
        UpsertPipelineAccessCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");

        var pipeline = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            request.PipelineIdOrCode,
            ct
        );
        if (pipeline is null || pipeline.IsDeleted || pipeline.TenantId != tenantId.Value)
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", "Pipeline was not found.");

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.pipelines.manage")
            && !_currentUser.HasPermission("crm.pipelines.restricted.override")
        )
        {
            var grants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            );
            if (grants.ManagedPipelineIds is null || !grants.ManagedPipelineIds.Contains(pipeline.Id))
            {
                return Error.Forbidden(
                    "CRM_FORBIDDEN",
                    "Managing pipeline access requires crm.pipelines.manage or Pipeline Manager access."
                );
            }
        }

        var normalizedKind = string.Equals(request.PrincipalKind?.Trim(), "Team", StringComparison.OrdinalIgnoreCase)
            ? "Team"
            : string.Equals(request.PrincipalKind?.Trim(), "User", StringComparison.OrdinalIgnoreCase)
                ? "User"
                : null;
        if (normalizedKind is null)
            return Error.Validation("CRM_INVALID_PRINCIPAL_KIND", "PrincipalKind must be 'User' or 'Team'.");

        if (!CrmViewNarrowingComposer.TryResolveWireGuid(request.PrincipalId, _idEncryption, out var principalGuid))
            return Error.Validation("CRM_INVALID_PRINCIPAL_ID", "Invalid PrincipalId.");

        if (
            !Enum.TryParse<CrmPipelineAccessLevel>(request.AccessLevel?.Trim(), ignoreCase: true, out var level)
            || level == CrmPipelineAccessLevel.None
        )
        {
            return Error.Validation("CRM_INVALID_ACCESS_LEVEL", "AccessLevel must be Viewer, Participant, or Manager.");
        }

        if (normalizedKind == "User" && _userLookupReader is not null)
        {
            var validUser = await _userLookupReader.IsActiveUserInTenantAsync(tenantId.Value, principalGuid, ct);
            if (!validUser)
                return Error.Validation("CRM_INVALID_USER", "Principal user is not active in this tenant.");
        }
        else if (normalizedKind == "Team" && _teamLookupReader is not null)
        {
            var validTeam = await _teamLookupReader.IsActiveTeamInTenantAsync(tenantId.Value, principalGuid, ct);
            if (!validTeam)
                return Error.Validation("CRM_INVALID_TEAM", "Principal team is not active in this tenant.");
        }

        var utcNow = DateTime.UtcNow;
        var existing = await _accessRepository.FindActiveEntryAsync(
            tenantId.Value,
            pipeline.Id,
            normalizedKind,
            principalGuid,
            ct
        );

        CrmPipelineAccess entry;
        if (existing is not null)
        {
            existing.AccessLevel = level;
            existing.ExpiresAtUtc = request.ExpiresAtUtc;
            existing.GrantedByUserId = callerUserId.Value;
            existing.GrantedAtUtc = utcNow;
            existing.AdvanceRowVersion();
            entry = existing;
        }
        else
        {
            entry = new CrmPipelineAccess
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                PipelineId = pipeline.Id,
                PrincipalKind = normalizedKind,
                PrincipalId = principalGuid,
                AccessLevel = level,
                GrantedByUserId = callerUserId.Value,
                GrantedAtUtc = utcNow,
                ExpiresAtUtc = request.ExpiresAtUtc,
            };
            await _accessRepository.AddAsync(entry, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new CrmPipelineAccessDto(
                Id: _idEncryption.Encrypt(entry.Id),
                PipelineId: _idEncryption.Encrypt(entry.PipelineId),
                PrincipalKind: entry.PrincipalKind,
                PrincipalId: _idEncryption.Encrypt(entry.PrincipalId),
                PrincipalDisplayName: null,
                AccessLevel: entry.AccessLevel.ToString(),
                GrantedByUserId: _idEncryption.Encrypt(entry.GrantedByUserId),
                GrantedAtUtc: entry.GrantedAtUtc,
                ExpiresAtUtc: entry.ExpiresAtUtc,
                RowVersion: entry.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(entry.RowVersion)
                    : string.Empty
            )
        );
    }
}
