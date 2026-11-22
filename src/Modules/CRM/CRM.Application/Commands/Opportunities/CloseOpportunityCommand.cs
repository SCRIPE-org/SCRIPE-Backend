using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to close an Opportunity as Won or Lost (PD-1, PD-4).
/// </summary>
public sealed record CloseOpportunityCommand(
    string OpportunityId,
    OpportunityStatus Outcome,
    DealKind DealKind = DealKind.NewBusiness,
    HqOutcomeKind? HqOutcomeKind = null,
    string? TargetExistingTenantId = null,
    string? LossReasonCode = null,
    string? CompetitorName = null,
    string? CloseNotes = null,
    string? ApprovalEvidenceRef = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = "",
    string? ProvisioningTenantName = null,
    string? ProvisioningTenantCode = null,
    string? ProvisioningAdminEmail = null,
    string? ProvisioningEditionId = null,
    string? ProvisioningSubscriptionType = null
)
    : ICommand<CrmOpportunityDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
