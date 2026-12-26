using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>Get a canonical Contact identity with its safe typed profile projection.</summary>
public sealed record GetContactProfileByIdQuery(Guid Id)
    : IQuery<Result<ContactProfileResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
