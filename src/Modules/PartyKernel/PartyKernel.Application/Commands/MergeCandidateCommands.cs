using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new mergeCandidate
/// </summary>
public sealed record CreateMergeCandidateCommand(
Guid PrimaryPartyId,
Guid DuplicatePartyId,
MergeCandidateStatus Status,
decimal MatchScore,
string? Reason
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
}

/// <summary>
/// Update an existing mergeCandidate
/// </summary>
public sealed record UpdateMergeCandidateCommand(
    string Id,
    Guid PrimaryPartyId,
    Guid DuplicatePartyId,
    MergeCandidateStatus Status,
    decimal MatchScore,
    string? Reason
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
}

/// <summary>
/// Delete a mergeCandidate (soft delete)
/// </summary>
public sealed record DeleteMergeCandidateCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
}
