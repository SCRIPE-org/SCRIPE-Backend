using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Handles assigning owner user or team to a CRM lead with optimistic concurrency and D4 RLS.
/// </summary>
public sealed class AssignLeadOwnerCommandHandler : IRequestHandler<AssignLeadOwnerCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public AssignLeadOwnerCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmLeadDto>> Handle(AssignLeadOwnerCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var decryptedOwnerId = _idEncryption.TryDecrypt(request.OwnerUserId);
        if (!decryptedOwnerId.HasValue || decryptedOwnerId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_INVALID_USER_ID", "Target owner user ID is invalid.");
        }

        Guid? decryptedTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            decryptedTeamId = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeamId.HasValue || decryptedTeamId.Value == Guid.Empty)
            {
                return Error.Validation("CRM_INVALID_TEAM_ID", "Target team ID is invalid.");
            }
        }

        var lead = await _leadRepository.GetByIdAsync(decryptedLeadId.Value, ct);
        if (lead == null || lead.IsDeleted)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = Array.Empty<Guid>();
        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        // Optimistic concurrency check
        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "ExpectedRowVersion is required for concurrency control.");
        }

        var currentBase64 = lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
        if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
        {
            return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The lead was modified by another operation.");
        }

        lead.AssignOwner(decryptedOwnerId.Value, decryptedTeamId);
        lead.RowVersion = Guid.NewGuid().ToByteArray();

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        return CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
    }
}
