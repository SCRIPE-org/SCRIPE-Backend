using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Transition a lead to a new CRM status.
/// Optionally sends a branded notification email to the lead.
/// </summary>
public sealed record UpdateLeadStatusCommand(
    Guid LeadId,
    LeadStatus NewStatus,
    string? Notes = null,

    /// <summary>
    /// When true, a status-notification email is sent to the lead email address.
    /// Defaults to false — admin opts-in per status change.
    /// </summary>
    bool SendNotification = false,

    /// <summary>
    /// Optional override for the email subject line.
    /// If null, the default template subject for the target status is used.
    /// </summary>
    string? EmailSubjectOverride = null,

    /// <summary>
    /// Optional HTML body override for the notification email.
    /// If null, the default branded template for the target status is rendered.
    /// </summary>
    string? EmailBodyOverride = null
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["LeadStatus:"];
}
