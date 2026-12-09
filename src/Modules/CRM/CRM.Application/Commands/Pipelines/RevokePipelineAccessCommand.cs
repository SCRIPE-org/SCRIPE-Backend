using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Revokes an active ACL entry on a CRM pipeline.
/// </summary>
public sealed record RevokePipelineAccessCommand(
    string PipelineIdOrCode,
    string AccessEntryId,
    string? IdempotencyKey = null
) : ICommand<bool>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

public sealed class RevokePipelineAccessCommandHandler
    : IRequestHandler<RevokePipelineAccessCommand, Result<bool>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmPipelineAccessRepository _accessRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public RevokePipelineAccessCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmPipelineAccessRepository accessRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _pipelineRepository = pipelineRepository;
        _accessRepository = accessRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<bool>> Handle(
        RevokePipelineAccessCommand request,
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
                    "Revoking pipeline access requires crm.pipelines.manage or Pipeline Manager access."
                );
            }
        }

        if (!CrmViewNarrowingComposer.TryResolveWireGuid(request.AccessEntryId, _idEncryption, out var entryId))
            return Error.Validation("CRM_INVALID_ACCESS_ENTRY_ID", "Invalid pipeline access entry ID.");

        var entry = await _accessRepository.GetByIdAsync(tenantId.Value, entryId, ct);
        if (entry is null || entry.PipelineId != pipeline.Id || entry.RevokedAtUtc != null)
            return Error.NotFound("CRM_PIPELINE_ACCESS_NOT_FOUND", "Pipeline access entry was not found.");

        entry.RevokedAtUtc = DateTime.UtcNow;
        entry.AdvanceRowVersion();
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
