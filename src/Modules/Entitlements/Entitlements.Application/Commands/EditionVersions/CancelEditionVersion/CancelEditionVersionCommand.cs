using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;

/// <summary>Cancel a pending/rolling edition version.</summary>
/// <summary>
/// Represents the CancelEditionVersionCommand type.
/// </summary>
public sealed record CancelEditionVersionCommand(string EditionId, string VersionId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}
