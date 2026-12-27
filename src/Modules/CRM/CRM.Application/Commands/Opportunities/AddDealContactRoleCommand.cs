using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to add a stakeholder contact role to an opportunity's buying committee.
/// </summary>
public sealed record AddDealContactRoleCommand(
    string OpportunityId,
    string? CanonicalContactId,
    string StakeholderRole = "DecisionMaker",
    bool IsPrimary = false,
    string? Notes = null,
    string? IdempotencyKey = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : ICommand<CrmDealContactRoleDto>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}
