using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>Get a canonical Party identity with its safe typed profile projection.</summary>
public sealed record GetPartyProfileByIdQuery(Guid Id)
    : IQuery<Result<PartyProfileResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
