using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>
/// Transition a lead status using the encrypted lead ID (as passed by the API controller).
/// </summary>
public sealed record UpdateLeadStatusByEncryptedIdCommand(
    string EncryptedLeadId,
    LeadStatus NewStatus,
    string? Notes = null,
    bool SendNotification = false,
    string? EmailSubjectOverride = null,
    string? EmailBodyOverride = null
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["LeadStatusByEncryptedId:"];
}
