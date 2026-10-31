using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Leads.DTOs;

namespace CRM.Application.Leads.Queries;

/// <summary>
/// Query to retrieve a single CRM Lead by ID with D4 access control.
/// Supports both raw internal Guid and encrypted wire ID.
/// </summary>
public sealed record GetLeadByIdQuery(
    Guid? LeadId = null,
    string? EncryptedId = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<CrmLeadDto>>, IRequireFeature
{
    public GetLeadByIdQuery(Guid leadId, IReadOnlyCollection<Guid>? callerTeamIds = null)
        : this(leadId, null, callerTeamIds) { }

    public GetLeadByIdQuery(string encryptedId, IReadOnlyCollection<Guid>? callerTeamIds = null)
        : this(null, encryptedId, callerTeamIds) { }

    public string RequiredFeatureName => "CRM.Enabled";
}
