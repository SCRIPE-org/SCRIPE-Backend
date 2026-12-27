using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="ConvertLeadToOpportunityCommand"/> that converts a qualified or active lead into an opportunity, account, and contact.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
    : IRequestHandler<ConvertLeadToOpportunityCommand, Result<ConvertLeadResultDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmPersonContactRefRepository _personContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmContactDirectoryWriteFacade? _contactWriteFacade;
    private readonly IWorkflowEngine _workflowEngine;
    private readonly CrmStageGovernanceDependencies? _governanceDependencies;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConvertLeadToOpportunityCommandHandler"/> class.
    /// </summary>
    public ConvertLeadToOpportunityCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmAccountContactRefRepository accountContactRefRepository,
        ICrmPersonContactRefRepository personContactRefRepository,
        ICrmContactOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmContactDirectoryWriteFacade? contactWriteFacade = null,
        IWorkflowEngine? workflowEngine = null,
        CrmStageGovernanceDependencies? governanceDependencies = null
    )
    {
        _leadRepository = leadRepository;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _accountContactRefRepository = accountContactRefRepository;
        _personContactRefRepository = personContactRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactWriteFacade = contactWriteFacade;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _governanceDependencies = governanceDependencies;
    }

    /// <summary>
    /// Executes the lead-to-opportunity conversion workflow with Contacts provisioning and stage exit gate enforcement.
    /// </summary>
    public async Task<Result<ConvertLeadResultDto>> Handle(
        ConvertLeadToOpportunityCommand request,
        CancellationToken ct
    )
    {
        var contextResult = ValidateCallerContext();
        if (!contextResult.IsSuccess)
            return contextResult.Error;

        var (tenantId, callerUserId) = contextResult.Value;

        var preflightResult = await ValidateAndCheckReplayAsync(
            request,
            tenantId,
            callerUserId,
            ct
        );
        if (!preflightResult.IsSuccess)
        {
            return preflightResult.Error;
        }

        var (leadId, idempotencyKeyHash, payloadHash, replayResult) = preflightResult.Value;
        if (replayResult is not null)
        {
            return replayResult;
        }

        var prereqResult = await ValidateConversionPrerequisitesAsync(
            request,
            leadId,
            tenantId,
            callerUserId,
            ct
        );
        if (!prereqResult.IsSuccess)
        {
            return prereqResult.Error;
        }

        var (lead, pipeline, stage) = prereqResult.Value;
        var wasCountedBeforeConversion = lead.Status != LeadStatus.Converted;

        var convertWorkflowErr = await EvaluateConvertWorkflowGateAsync(lead, request, ct);
        if (convertWorkflowErr is not null)
        {
            return convertWorkflowErr;
        }

        if (
            await CrmWriteFlsGuard.EnsureAllowedAsync(
                _restrictedFieldsResolver,
                _currentUser,
                request,
                ct
            ) is
            { } leadFlsErr
        )
            return leadFlsErr;

        return await FinalizeAndPersistConversionAsync(
            request,
            lead,
            pipeline,
            stage,
            leadId,
            tenantId,
            callerUserId,
            idempotencyKeyHash,
            payloadHash,
            wasCountedBeforeConversion,
            ct
        );
    }
}
