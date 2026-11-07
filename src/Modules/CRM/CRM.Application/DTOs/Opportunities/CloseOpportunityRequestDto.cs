using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for closing an Opportunity as Won or Lost.
/// </summary>
public sealed record CloseOpportunityRequestDto(
    OpportunityStatus Outcome,
    DealKind DealKind = DealKind.NewBusiness,
    HqOutcomeKind? HqOutcomeKind = null,
    string? TargetExistingTenantId = null,
    string? LossReasonCode = null,
    string? CompetitorName = null,
    string? CloseNotes = null,
    string? ApprovalEvidenceRef = null,
    string ExpectedRowVersion = "",
    string? ProvisioningTenantName = null,
    string? ProvisioningTenantCode = null,
    string? ProvisioningAdminEmail = null,
    string? ProvisioningEditionId = null,
    string? ProvisioningSubscriptionType = null
);
