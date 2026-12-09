using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Records a persistent, payload-bound commercial approval or rejection decision on an opportunity transition.
/// </summary>
public sealed record RecordOpportunityApprovalCommand(
    string OpportunityId,
    string ToStageKey,
    string RoleKey,
    string Status = "Approved",
    string? TransitionId = null,
    string? DecisionNotes = null,
    string? IdempotencyKey = null
) : ICommand<CrmApprovalDecisionDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

public sealed class RecordOpportunityApprovalCommandHandler
    : IRequestHandler<RecordOpportunityApprovalCommand, Result<CrmApprovalDecisionDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmApprovalDecisionRepository _approvalRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public RecordOpportunityApprovalCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmApprovalDecisionRepository approvalRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _opportunityRepository = opportunityRepository;
        _approvalRepository = approvalRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<CrmApprovalDecisionDto>> Handle(
        RecordOpportunityApprovalCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.approvals.decide"))
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.approvals.decide.");

        if (!CrmViewNarrowingComposer.TryResolveWireGuid(request.OpportunityId, _idEncryption, out var oppId))
            return Error.Validation("CRM_INVALID_OPPORTUNITY_ID", "Invalid opportunity identifier.");
        if (string.IsNullOrWhiteSpace(request.ToStageKey))
            return Error.Validation("CRM_TARGET_STAGE_REQUIRED", "ToStageKey is required.");
        if (string.IsNullOrWhiteSpace(request.RoleKey))
            return Error.Validation("CRM_ROLE_KEY_REQUIRED", "RoleKey is required.");
        if (
            !Enum.TryParse<CrmApprovalDecisionStatus>(request.Status?.Trim(), ignoreCase: true, out var status)
            || status == CrmApprovalDecisionStatus.Pending
        )
            return Error.Validation("CRM_INVALID_APPROVAL_STATUS", "Status must be Approved or Rejected.");

        var opp = await _opportunityRepository.GetByIdAsync(oppId, ct);
        if (opp is null || opp.IsDeleted || opp.TenantId != tenantId.Value)
            return Error.NotFound("NotFound", "Opportunity was not found.");

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opp,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );
        if (!canView)
            return Error.NotFound("NotFound", "Opportunity was not found.");

        Guid? transitionId = null;
        if (!string.IsNullOrWhiteSpace(request.TransitionId))
        {
            if (CrmViewNarrowingComposer.TryResolveWireGuid(request.TransitionId, _idEncryption, out var parsedTransitionId))
                transitionId = parsedTransitionId;
        }

        var fromStage = opp.StageKey ?? string.Empty;
        var toStage = request.ToStageKey.Trim();
        var roleKey = request.RoleKey.Trim();
        var payloadFingerprint =
            $"{tenantId.Value:N}|{opp.Id:N}|{fromStage}|{toStage}|{roleKey}|{opp.EstimatedAmount:0.00}|{opp.CurrencyCode}";
        var payloadHash = CrmIdempotencyHelper.ComputeSha256(payloadFingerprint);

        var decision = new CrmApprovalDecision
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opp.Id,
            PipelineId = opp.PipelineId,
            TransitionId = transitionId,
            FromStageKey = fromStage,
            ToStageKey = toStage,
            RoleKey = roleKey,
            ApproverUserId = callerUserId.Value,
            Status = status,
            AmountSnapshot = opp.EstimatedAmount,
            CurrencyCode = opp.CurrencyCode ?? "SAR",
            DecisionNotes = string.IsNullOrWhiteSpace(request.DecisionNotes)
                ? null
                : request.DecisionNotes.Trim(),
            PayloadHash = payloadHash,
            DecidedAtUtc = DateTime.UtcNow,
        };

        await _approvalRepository.AddAsync(decision, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new CrmApprovalDecisionDto(
                Id: _idEncryption.Encrypt(decision.Id),
                OpportunityId: _idEncryption.Encrypt(decision.OpportunityId),
                PipelineId: decision.PipelineId.HasValue ? _idEncryption.Encrypt(decision.PipelineId.Value) : null,
                TransitionId: decision.TransitionId.HasValue ? _idEncryption.Encrypt(decision.TransitionId.Value) : null,
                FromStageKey: decision.FromStageKey,
                ToStageKey: decision.ToStageKey,
                RoleKey: decision.RoleKey,
                ApproverUserId: _idEncryption.Encrypt(decision.ApproverUserId),
                Status: decision.Status.ToString(),
                AmountSnapshot: decision.AmountSnapshot,
                CurrencyCode: decision.CurrencyCode,
                DecisionNotes: decision.DecisionNotes,
                PayloadHash: decision.PayloadHash,
                DecidedAtUtc: decision.DecidedAtUtc
            )
        );
    }
}
