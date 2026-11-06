using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Leads.DTOs;
using CRM.Application.Opportunities.Commands;
using CRM.Application.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to transition a CRM Lead across dynamic 2..N workflow stages (`SCRIPE-752`).
/// </summary>
public sealed record MoveLeadStageCommand(
    string LeadId,
    string TargetStageKey,
    string? Reason = null,
    string? AuditNote = null,
    string? QualificationNotes = null,
    string? DisqualificationReasonCode = null,
    string ExpectedRowVersion = "",
    IReadOnlyDictionary<string, string>? CustomFields = null,
    string? IdempotencyKey = null
) : ICommand<CrmLeadDto>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

/// <summary>
/// Validator for <see cref="MoveLeadStageCommand"/>.
/// </summary>
public sealed class MoveLeadStageCommandValidator : AbstractValidator<MoveLeadStageCommand>
{
    public MoveLeadStageCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty();
        RuleFor(x => x.TargetStageKey).NotEmpty().MaximumLength(120);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

/// <summary>
/// Handler for <see cref="MoveLeadStageCommand"/> powered by <see cref="IWorkflowEngine"/> and <see cref="CrmLead.MoveWorkflowStage"/>.
/// </summary>
public sealed class MoveLeadStageCommandHandler : IRequestHandler<MoveLeadStageCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IWorkflowEngine _workflowEngine;

    public MoveLeadStageCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IWorkflowEngine? workflowEngine = null)
    {
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
    }

    public async Task<Result<CrmLeadDto>> Handle(MoveLeadStageCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        if (!_currentUser.IsSystemProtectedAdmin &&
            !_currentUser.HasPermission("crm.leads.update") &&
            !_currentUser.HasPermission("crm.leads.qualify") &&
            !_currentUser.HasPermission("crm.leads.convert"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission to move lead stages.");
        }

        Guid leadGuid;
        var decrypted = _idEncryption.TryDecrypt(request.LeadId);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            leadGuid = decrypted.Value;
        }
        else if (!Guid.TryParse(request.LeadId, out leadGuid))
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var lead = await _leadRepository.GetByIdAsync(leadGuid, ct);
        if (lead is null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.QualificationNotes))
        {
            lead.QualificationNotes = request.QualificationNotes.Trim();
        }
        if (!string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
        {
            lead.DisqualificationReasonCode = request.DisqualificationReasonCode.Trim();
            lead.DisqualificationReason = request.Reason?.Trim() ?? request.DisqualificationReasonCode.Trim();
        }

        var pipeline = await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        var stages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList() ?? new List<CrmPipelineStage>();

        var currentStageKey = !string.IsNullOrWhiteSpace(lead.StageKey)
            ? lead.StageKey
            : MapStatusToStageKey(lead.Status);

        var currentStage = stages.FirstOrDefault(s => string.Equals(s.StageKey, currentStageKey, StringComparison.OrdinalIgnoreCase));
        var targetStage = stages.FirstOrDefault(s => string.Equals(s.StageKey, request.TargetStageKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (targetStage is null && stages.Count > 0)
        {
            return Error.Validation("CRM_WORKFLOW_TARGET_NOT_FOUND", $"Target stage '{request.TargetStageKey}' does not exist in active Lead workflow.");
        }

        // Validate exit gates on currentStage when advancing forward
        if (currentStage is not null && targetStage is not null && targetStage.SortOrder > currentStage.SortOrder)
        {
            var exitErr = ValidateLeadExitGates(lead, currentStage, request.CustomFields);
            if (exitErr is not null)
            {
                return exitErr;
            }
        }

        var triggersDealConversion = targetStage?.TriggerDealConversion ?? false;

        if (pipeline is not null && targetStage is not null && WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
            var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perm in referencedPerms)
            {
                if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                {
                    grantedPerms.Add(perm);
                }
            }

            var hasVerifiedParty = lead.VerifiedPartyId.HasValue ||
                                   lead.OrganizationPartyId.HasValue ||
                                   lead.PersonPartyId.HasValue ||
                                   lead.AccountId.HasValue;

            var effectiveReason = !string.IsNullOrWhiteSpace(request.Reason)
                ? request.Reason.Trim()
                : request.AuditNote?.Trim();

            var recordFields = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["leadPhoneOrEmail"] = !string.IsNullOrWhiteSpace(lead.Email) ? lead.Email : lead.Phone,
                ["leadSource"] = lead.Source,
                ["leadBantNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes) ? lead.QualificationNotes : lead.Notes,
                ["qualificationNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes) ? lead.QualificationNotes : lead.Notes
            };
            if (request.CustomFields is { Count: > 0 })
            {
                foreach (var kv in request.CustomFields)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key))
                    {
                        recordFields[kv.Key.Trim()] = kv.Value;
                        if (!kv.Key.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                        {
                            recordFields[$"custom:{kv.Key.Trim()}"] = kv.Value;
                        }
                    }
                }
            }

            var evalContext = new WorkflowEvaluationContext(
                CurrentStageKey: currentStageKey,
                TargetStageKey: targetStage.StageKey,
                ActorUserId: _currentUser.Id,
                UserPermissions: grantedPerms,
                HasVerifiedParty: hasVerifiedParty,
                EstimatedAmount: lead.EstimatedValue,
                Reason: effectiveReason,
                AuditNote: request.AuditNote ?? effectiveReason,
                RecordFields: recordFields,
                ValidateInputProvided: true);

            var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
            if (!evalResult.IsAllowed)
            {
                var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
                var msg = evalResult.ErrorMessage ?? "Lead workflow transition is not allowed.";
                if (code is "CRM_WORKFLOW_TRANSITION_LOCKED" or "CRM_STAGE_OVERRIDE_FORBIDDEN" or "CRM_TRANSITION_API_ONLY")
                {
                    return Error.Forbidden(code, msg);
                }
                return Error.Validation(code, msg);
            }

            triggersDealConversion = evalResult.TriggersDealConversion;
        }

        lead.MoveWorkflowStage(
            stageKey: targetStage?.StageKey ?? request.TargetStageKey.Trim(),
            statusCategory: targetStage?.StatusCategory ?? "in_progress",
            labelEn: targetStage?.LabelEn ?? request.TargetStageKey.Trim(),
            labelAr: targetStage?.LabelAr,
            pipelineId: pipeline?.Id,
            stageId: targetStage?.Id);

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
        return dto with { TriggerDealConversion = triggersDealConversion };
    }

    private static Error? ValidateLeadExitGates(
        CrmLead lead,
        CrmPipelineStage currentStage,
        IReadOnlyDictionary<string, string>? customFields)
    {
        if (string.IsNullOrWhiteSpace(currentStage.RequiredExitFieldsJson))
        {
            return null;
        }

        try
        {
            var exitFields = JsonSerializer.Deserialize<List<string>>(currentStage.RequiredExitFieldsJson);
            if (exitFields is null || exitFields.Count == 0)
            {
                return null;
            }

            foreach (var field in exitFields)
            {
                if (string.Equals(field, "leadPhoneOrEmail", StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrWhiteSpace(lead.Email) && string.IsNullOrWhiteSpace(lead.Phone))
                {
                    return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Phone or Email is required before exiting stage '{currentStage.LabelEn}'.");
                }

                if (string.Equals(field, "leadSource", StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrWhiteSpace(lead.Source))
                {
                    return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Lead Source is required before exiting stage '{currentStage.LabelEn}'.");
                }

                if ((string.Equals(field, "leadBantNotes", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(field, "qualificationNotes", StringComparison.OrdinalIgnoreCase)) &&
                    string.IsNullOrWhiteSpace(lead.QualificationNotes) && string.IsNullOrWhiteSpace(lead.Notes))
                {
                    return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Qualification / BANT Notes are required before exiting stage '{currentStage.LabelEn}'.");
                }

                if ((string.Equals(field, "leadAccountOrContact", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase)) &&
                    !lead.VerifiedPartyId.HasValue && !lead.OrganizationPartyId.HasValue && !lead.PersonPartyId.HasValue && !lead.AccountId.HasValue)
                {
                    return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"A verified Account or Contact is required before exiting stage '{currentStage.LabelEn}'.");
                }

                if (field.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                {
                    var bare = field.Substring("custom:".Length);
                    var hasInRequest = customFields != null &&
                                       ((customFields.TryGetValue(field, out var v1) && !string.IsNullOrWhiteSpace(v1)) ||
                                        (customFields.TryGetValue(bare, out var v2) && !string.IsNullOrWhiteSpace(v2)));
                    if (!hasInRequest && !MoveOpportunityStageCommandHandler.IsCustomExitFieldPopulated(lead.Notes, field))
                    {
                        return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Required custom field '{field}' must be populated before exiting stage '{currentStage.LabelEn}'.");
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON
        }

        return null;
    }

    private static string MapStatusToStageKey(LeadStatus status) => status switch
    {
        LeadStatus.New => "lead.new",
        LeadStatus.Working => "lead.working",
        LeadStatus.Qualified => "lead.qualified",
        LeadStatus.Converted => "lead.converted",
        LeadStatus.Disqualified => "lead.disqualified",
        _ => "lead.new"
    };
}
