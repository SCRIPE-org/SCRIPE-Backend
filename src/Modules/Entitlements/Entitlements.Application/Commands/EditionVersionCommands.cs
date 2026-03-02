using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

/// <summary>Create a new draft version of an edition (snapshots current features).</summary>
public sealed record CreateEditionVersionCommand(string EditionId, string? ChangeNotes)
    : ICommand<string>,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>Publish an edition version with a rollout strategy.</summary>
public sealed record PublishEditionVersionCommand(
    string EditionId,
    string VersionId,
    string RolloutStrategy,
    DateTime? ScheduledAt,
    int? CanaryPercentage
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>Cancel a pending/rolling edition version.</summary>
public sealed record CancelEditionVersionCommand(string EditionId, string VersionId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}
