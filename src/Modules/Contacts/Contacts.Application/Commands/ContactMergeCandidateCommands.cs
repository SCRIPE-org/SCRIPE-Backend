using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new contactMergeCandidate
/// </summary>
public sealed record CreateMergeCandidateCommand(
    Guid PrimaryContactId,
    Guid DuplicateContactId,
    MergeCandidateStatus Status,
    decimal MatchScore,
    string? Reason
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactMergeCandidates:"];
    public string RestrictableResource => "merge-candidates";
}

/// <summary>
/// Update an existing contactMergeCandidate
/// </summary>
public sealed record UpdateMergeCandidateCommand(
    Guid Id,
    Guid PrimaryContactId,
    Guid DuplicateContactId,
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
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactMergeCandidates:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "merge-candidates" key. This full
    /// replacement includes nullable Reason and default-valued status/score fields, so any
    /// restriction on the resource blocks the whole write.
    /// </summary>
    public string RestrictableResource => "merge-candidates";
}

/// <summary>
/// Delete a contactMergeCandidate (soft delete)
/// </summary>
public sealed record DeleteMergeCandidateCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactMergeCandidates:"];
}
