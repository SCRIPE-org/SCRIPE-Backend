using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.AddLeadNote;

/// <summary>
/// Adds a standalone internal note to a lead's activity timeline
/// without changing its CRM status.
/// </summary>
public sealed record AddLeadNoteCommand(
    string LeadId,
    string Note
) : ICommand;
