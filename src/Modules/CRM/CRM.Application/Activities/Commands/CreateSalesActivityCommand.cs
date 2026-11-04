using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Activities.DTOs;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Activities.Commands;

public sealed record CreateSalesActivityCommand(
    string ActivityKind,
    string Summary,
    string? BodyText = null,
    string? LeadId = null,
    string? AccountId = null,
    string? OpportunityId = null,
    bool ContainsPii = false,
    DateTime? OccurredAtUtc = null
) : IRequest<Result<SalesActivityDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Activities.Enabled";
}

public sealed class CreateSalesActivityCommandHandler : IRequestHandler<CreateSalesActivityCommand, Result<SalesActivityDto>>
{
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public CreateSalesActivityCommandHandler(
        ICrmSalesActivityRepository activityRepository,
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _activityRepository = activityRepository;
        _leadRepository = leadRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<SalesActivityDto>> Handle(CreateSalesActivityCommand request, CancellationToken ct)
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

        if (string.IsNullOrWhiteSpace(request.Summary))
        {
            return Error.Validation("CRM_ACTIVITY_SUMMARY_REQUIRED", "Activity summary is required.");
        }

        if (request.Summary.Length > 500)
        {
            return Error.Validation("CRM_ACTIVITY_SUMMARY_TOO_LONG", "Summary must be 500 characters or fewer.");
        }

        if (!Enum.TryParse<SalesActivityKind>(request.ActivityKind, true, out var kind))
        {
            return Error.Validation("CRM_ACTIVITY_INVALID_KIND", $"Unknown activity kind '{request.ActivityKind}'. Must be Note, CallLog, or MeetingLog.");
        }

        if (string.IsNullOrWhiteSpace(request.LeadId) &&
            string.IsNullOrWhiteSpace(request.AccountId) &&
            string.IsNullOrWhiteSpace(request.OpportunityId))
        {
            return Error.Validation("CRM_ACTIVITY_PARENT_REQUIRED", "At least one parent record (leadId, accountId, or opportunityId) must be supplied.");
        }

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct);

        Guid? parentLeadId = null;
        Guid? parentAccountId = null;
        Guid? parentOppId = null;
        Guid? linkedPartyId = null;

        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decLeadId = _idEncryption.TryDecrypt(request.LeadId) ?? (Guid.TryParse(request.LeadId, out var g) ? g : null);
            if (!decLeadId.HasValue) return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");

            var lead = await _leadRepository.GetByIdAsync(decLeadId.Value, ct);
            if (lead == null || lead.TenantId != tenantId.Value || lead.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            if (!_visibilityPolicy.IsVisible(lead, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to log activities on this lead.");
            }

            parentLeadId = lead.Id;
            linkedPartyId = lead.OrganizationPartyId ?? lead.PersonPartyId;
        }

        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAccountId = _idEncryption.TryDecrypt(request.AccountId) ?? (Guid.TryParse(request.AccountId, out var g) ? g : null);
            if (!decAccountId.HasValue) return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified account does not exist.");

            var account = await _accountRepository.GetByIdAsync(decAccountId.Value, ct);
            if (account == null || account.TenantId != tenantId.Value || account.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified account does not exist.");
            }

            if (!_visibilityPolicy.IsVisible(account, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to log activities on this account.");
            }

            parentAccountId = account.Id;
            linkedPartyId ??= account.PartyId;
        }

        if (!string.IsNullOrWhiteSpace(request.OpportunityId))
        {
            var decOppId = _idEncryption.TryDecrypt(request.OpportunityId) ?? (Guid.TryParse(request.OpportunityId, out var g) ? g : null);
            if (!decOppId.HasValue) return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified opportunity does not exist.");

            var opp = await _opportunityRepository.GetByIdAsync(decOppId.Value, ct);
            if (opp == null || opp.TenantId != tenantId.Value || opp.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified opportunity does not exist.");
            }

            if (!_visibilityPolicy.IsVisible(opp, tenantId.Value, callerUserId.Value, Array.Empty<Guid>(), activeGrants))
            {
                return Error.Forbidden("CRM_ACCESS_DENIED", "You do not have permission to log activities on this opportunity.");
            }

            parentOppId = opp.Id;
            linkedPartyId ??= opp.PartyId;
        }

        var actorDisplayName = _currentUser.Username ?? "CRM User";
        var occurredAt = request.OccurredAtUtc ?? DateTime.UtcNow;

        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            LeadId = parentLeadId,
            AccountId = parentAccountId,
            OpportunityId = parentOppId,
            PartyId = linkedPartyId,
            ActivityKind = kind,
            Summary = request.Summary.Trim(),
            BodyText = request.BodyText?.Trim(),
            ContainsPii = request.ContainsPii,
            ActorUserId = callerUserId.Value,
            ActorDisplaySnapshot = actorDisplayName,
            OccurredAtUtc = occurredAt,
            IsActive = true
        };

        await _activityRepository.AddAsync(activity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new SalesActivityDto(
            ActivityId: _idEncryption.Encrypt(activity.Id),
            LeadId: activity.LeadId.HasValue ? _idEncryption.Encrypt(activity.LeadId.Value) : null,
            AccountId: activity.AccountId.HasValue ? _idEncryption.Encrypt(activity.AccountId.Value) : null,
            OpportunityId: activity.OpportunityId.HasValue ? _idEncryption.Encrypt(activity.OpportunityId.Value) : null,
            PartyId: activity.PartyId.HasValue ? _idEncryption.Encrypt(activity.PartyId.Value) : null,
            ActivityKind: activity.ActivityKind,
            Summary: activity.Summary,
            BodyText: activity.BodyText,
            WorkItemRefId: null,
            WorkItemStatus: null,
            CommunicationRefId: null,
            CommunicationDeliveryStatus: null,
            ActorUserId: _idEncryption.Encrypt(callerUserId.Value),
            ActorDisplaySnapshot: activity.ActorDisplaySnapshot,
            OccurredAtUtc: activity.OccurredAtUtc,
            MaskedFieldKeys: Array.Empty<string>()
        );

        return dto;
    }
}
