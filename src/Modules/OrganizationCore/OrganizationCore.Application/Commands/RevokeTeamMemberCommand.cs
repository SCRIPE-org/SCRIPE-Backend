using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Revokes an administrator's active membership in an organizational team.
/// </summary>
public sealed record RevokeTeamMemberCommand(string TeamId, string AdminId)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}
