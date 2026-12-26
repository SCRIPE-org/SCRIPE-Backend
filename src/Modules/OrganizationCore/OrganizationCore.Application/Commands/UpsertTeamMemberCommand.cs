using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Assigns or updates a user's membership and lead status in an organizational team.
/// </summary>
public sealed record UpsertTeamMemberCommand(
    string TeamId,
    string UserId,
    string? StaffMemberId = null,
    bool IsLead = false,
    DateTime? ValidFromUtc = null,
    DateTime? ValidToUtc = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}
