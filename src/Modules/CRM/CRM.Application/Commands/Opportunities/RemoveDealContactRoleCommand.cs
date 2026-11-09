using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to remove a stakeholder contact role from an opportunity's buying committee.
/// </summary>
public sealed record RemoveDealContactRoleCommand(
    string OpportunityId,
    string RoleId,
    string? IdempotencyKey = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : ICommand<bool>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}
