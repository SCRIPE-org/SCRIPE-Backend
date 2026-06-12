using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Transition a lead to a new CRM status.
/// </summary>
public sealed record UpdateLeadStatusCommand(
    Guid LeadId,
    LeadStatus NewStatus,
    string? Notes = null
) : ICommand;
