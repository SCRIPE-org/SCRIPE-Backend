using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

public sealed class GetOpportunityApprovalsQueryHandler
    : IRequestHandler<GetOpportunityApprovalsQuery, Result<IReadOnlyList<CrmApprovalDecisionDto>>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmApprovalDecisionRepository _approvalRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetOpportunityApprovalsQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmApprovalDecisionRepository approvalRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _opportunityRepository = opportunityRepository;
        _approvalRepository = approvalRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<CrmApprovalDecisionDto>>> Handle(
        GetOpportunityApprovalsQuery request,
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
        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.read")
            && !_currentUser.HasPermission("crm.approvals.decide")
        )
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "You do not have permission to read opportunity approvals."
            );

        if (
            !CrmViewNarrowingComposer.TryResolveWireGuid(
                request.OpportunityId,
                _idEncryption,
                out var oppId
            )
        )
            return Error.Validation(
                "CRM_INVALID_OPPORTUNITY_ID",
                "Invalid opportunity identifier."
            );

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

        var decisions = await _approvalRepository.GetByOpportunityAsync(tenantId.Value, opp.Id, ct);
        IReadOnlyList<CrmApprovalDecisionDto> dtos = decisions
            .Select(d => new CrmApprovalDecisionDto(
                Id: _idEncryption.Encrypt(d.Id),
                OpportunityId: _idEncryption.Encrypt(d.OpportunityId),
                PipelineId: d.PipelineId.HasValue
                    ? _idEncryption.Encrypt(d.PipelineId.Value)
                    : null,
                TransitionId: d.TransitionId.HasValue
                    ? _idEncryption.Encrypt(d.TransitionId.Value)
                    : null,
                FromStageKey: d.FromStageKey,
                ToStageKey: d.ToStageKey,
                RoleKey: d.RoleKey,
                ApproverUserId: _idEncryption.Encrypt(d.ApproverUserId),
                Status: d.Status.ToString(),
                AmountSnapshot: d.AmountSnapshot,
                CurrencyCode: d.CurrencyCode,
                DecisionNotes: d.DecisionNotes,
                PayloadHash: d.PayloadHash,
                DecidedAtUtc: d.DecidedAtUtc
            ))
            .ToList();

        return Result.Success(dtos);
    }
}
