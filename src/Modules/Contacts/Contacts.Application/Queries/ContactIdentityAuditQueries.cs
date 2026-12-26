using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>Read-only integrity counts for the authenticated tenant's Contact identities.</summary>
public sealed record GetContactIdentityAuditQuery
    : IQuery<Result<ContactIdentityAuditResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
