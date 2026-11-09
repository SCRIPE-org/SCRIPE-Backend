using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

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
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
    public string RestrictableResource => "mergecandidates";
}

/// <summary>
/// Update an existing mergeCandidate
/// </summary>
public sealed record UpdateMergeCandidateCommand(
    Guid Id,
    Guid PrimaryPartyId,
    Guid DuplicatePartyId,
    MergeCandidateStatus Status,
    decimal MatchScore,
    string? Reason
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "mergecandidates" key. This full
    /// replacement includes nullable Reason and default-valued status/score fields, so any
    /// restriction on the resource blocks the whole write.
    /// </summary>
    public string RestrictableResource => "mergecandidates";
}

/// <summary>
/// Delete a mergeCandidate (soft delete)
/// </summary>
public sealed record DeleteMergeCandidateCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["MergeCandidates:"];
}
