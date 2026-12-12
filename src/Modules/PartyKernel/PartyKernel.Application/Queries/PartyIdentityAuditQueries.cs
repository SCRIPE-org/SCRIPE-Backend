using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>Read-only integrity counts for the authenticated tenant's Party identities.</summary>
public sealed record GetPartyIdentityAuditQuery
    : IQuery<Result<PartyIdentityAuditResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
