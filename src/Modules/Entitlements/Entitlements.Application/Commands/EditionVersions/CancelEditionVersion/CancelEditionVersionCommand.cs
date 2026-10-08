using Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;

/// <summary>Cancel a pending/rolling edition version.</summary>
/// <summary>
/// Represents the CancelEditionVersionCommand type.
/// </summary>
public sealed record CancelEditionVersionCommand(string EditionId, string VersionId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}
