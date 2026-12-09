using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Atomically claims an unassigned CRM lead (<c>OwnerUserId == null</c>) for the calling user.
/// Requires <c>crm.leads.triage_unassigned</c> and verifies Option D record visibility.
/// </summary>
public sealed record ClaimUnassignedLeadCommand(
    string LeadId,
    string? ExpectedRowVersion = null,
    string? IdempotencyKey = null
) : ICommand<CrmLeadDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

public sealed class ClaimUnassignedLeadCommandHandler
    : IRequestHandler<ClaimUnassignedLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public ClaimUnassignedLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmLeadDto>> Handle(
        ClaimUnassignedLeadCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.leads.triage_unassigned")
            && !_currentUser.HasPermission("crm.records.assign")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Claiming an unassigned lead requires crm.leads.triage_unassigned."
            );
        }

        if (!CrmViewNarrowingComposer.TryResolveWireGuid(request.LeadId, _idEncryption, out var leadGuid))
            return Error.Validation("CRM_INVALID_LEAD_ID", "Invalid lead identifier.");

        var lead = await _leadRepository.GetByIdAsync(leadGuid, ct);
        if (lead is null || lead.IsDeleted || lead.TenantId != tenantId.Value)
            return Error.NotFound("NotFound", "Lead was not found.");

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );
        if (!canView)
            return Error.NotFound("NotFound", "Lead was not found.");

        if (lead.OwnerUserId.HasValue && lead.OwnerUserId.Value != Guid.Empty)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_ASSIGNED",
                "This lead has already been claimed by another owner."
            );
        }

        if (
            !string.IsNullOrWhiteSpace(request.ExpectedRowVersion)
            && lead.RowVersion is { Length: > 0 }
        )
        {
            var currentRv = Convert.ToBase64String(lead.RowVersion);
            if (!string.Equals(currentRv, request.ExpectedRowVersion.Trim(), StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The lead was modified by another user. Please refresh and try again."
                );
            }
        }

        lead.OwnerUserId = callerUserId.Value;
        lead.AdvanceRowVersion();
        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
        return Result.Success(dto);
    }
}
