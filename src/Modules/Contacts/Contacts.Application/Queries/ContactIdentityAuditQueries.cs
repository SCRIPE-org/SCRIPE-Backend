using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Contacts.Application.DTOs;

namespace Contacts.Application.Queries;

/// <summary>Read-only integrity counts for the authenticated tenant's Contact identities.</summary>
public sealed record GetPartyIdentityAuditQuery
    : IQuery<Result<PartyIdentityAuditResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
