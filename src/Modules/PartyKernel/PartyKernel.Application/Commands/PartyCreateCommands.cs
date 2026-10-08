using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>Atomically create a Party and Person profile.</summary>
public sealed record CreatePersonCommand(
    string FullName,
    DateTime? DateOfBirth,
    bool IsMinor) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyPeople:"];
}

/// <summary>Atomically create a Party and Organization profile.</summary>
public sealed record CreateOrganizationCommand(
    string LegalName,
    string? DisplayName) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyOrganizations:"];
}
