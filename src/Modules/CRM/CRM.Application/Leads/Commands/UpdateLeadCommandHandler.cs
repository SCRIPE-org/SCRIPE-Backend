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
/// Handles updating a CRM lead with optimistic concurrency, terminal status protection, and D4 Row-Level Security.
/// </summary>
public sealed class UpdateLeadCommandHandler : IRequestHandler<UpdateLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public UpdateLeadCommandHandler(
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

    public async Task<Result<CrmLeadDto>> Handle(UpdateLeadCommand request, CancellationToken ct)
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

        var decryptedId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var lead = await _leadRepository.GetByIdAsync(decryptedId.Value, ct);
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

        // Terminal state guard: Converted leads are permanently terminal; Disqualified leads can only be reopened via TargetStatus (New or Working)
        var isReopeningDisqualified = lead.Status == LeadStatus.Disqualified &&
                                      request.TargetStatus is LeadStatus.New or LeadStatus.Working;
        if (lead.Status == LeadStatus.Converted || (lead.IsTerminal && !isReopeningDisqualified))
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Terminal leads cannot be modified.");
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

        // Apply mutations
        if (request.Title != null) lead.Title = request.Title.Trim();
        if (request.FirstName != null) lead.FirstName = request.FirstName.Trim();
        if (request.LastName != null) lead.LastName = request.LastName.Trim();
        if (request.CompanyName != null) lead.CompanyName = request.CompanyName.Trim();
        if (request.SubmissionCompanyName != null)
        {
            lead.SubmissionCompanyName = request.SubmissionCompanyName.Trim();
            lead.CompanyName = request.SubmissionCompanyName.Trim();
        }
        if (request.SubmissionContactName != null)
        {
            lead.SubmissionContactName = request.SubmissionContactName.Trim();
        }
        if (request.SubmissionEmail != null)
        {
            lead.SubmissionEmail = request.SubmissionEmail.Trim().ToLowerInvariant();
            lead.Email = request.SubmissionEmail.Trim().ToLowerInvariant();
        }
        else if (request.Email != null)
        {
            lead.Email = request.Email.Trim().ToLowerInvariant();
        }

        if (request.SubmissionPhone != null)
        {
            lead.SubmissionPhone = request.SubmissionPhone.Trim();
            lead.Phone = request.SubmissionPhone.Trim();
        }
        else if (request.Phone != null)
        {
            lead.Phone = request.Phone.Trim();
        }

        if (request.SubmissionMessage != null) lead.SubmissionMessage = request.SubmissionMessage.Trim();
        if (request.SourceCode != null)
        {
            lead.SourceCode = request.SourceCode.Trim();
            lead.Source = request.SourceCode.Trim();
        }
        else if (request.Source != null)
        {
            lead.Source = request.Source.Trim();
        }

        if (request.SourceReference != null) lead.SourceReference = request.SourceReference.Trim();
        if (request.EstimatedValue.HasValue) lead.EstimatedValue = request.EstimatedValue.Value;
        if (request.Currency != null) lead.Currency = request.Currency.Trim().ToUpperInvariant();
        if (request.Notes != null) lead.Notes = request.Notes.Trim();

        if (request.TargetStatus is LeadStatus.New or LeadStatus.Working)
        {
            lead.TransitionStage(request.TargetStatus.Value);
        }
        else if (request.MarkWorking)
        {
            lead.MarkWorking();
        }

        lead.RowVersion = Guid.NewGuid().ToByteArray();

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        return CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
    }
}
