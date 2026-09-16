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
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "mergecandidates" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. Guards
    /// <c>Reason</c> (free-text notes).
    ///
    /// Accepted limitation: <c>Reason</c> is nullable and <c>UpdateMergeCandidateCommandHandler</c>
    /// assigns it unconditionally with no <c>!= null</c> guard, so a caller restricted from
    /// writing <c>Reason</c> can still send <c>null</c> to silently clear it -- indistinguishable
    /// from ordinary patch-omission. Same trade-off <c>UpdateAdminCommand</c> documents for its
    /// own patch-safe fields.
    /// </summary>
    public string RestrictableResource => "mergecandidates";
}

/// <summary>
/// Delete a mergeCandidate (soft delete)
/// </summary>
public sealed record DeleteMergeCandidateCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
}
