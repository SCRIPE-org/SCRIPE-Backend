using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new team
/// </summary>
public sealed record CreateTeamCommand(string Name, string DepartmentId)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}

/// <summary>
/// Update an existing team
/// </summary>
public sealed record UpdateTeamCommand(string Id, string Name, string DepartmentId)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "teams" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>TeamsController</c>. Guards
    /// <c>Name</c>, a mandatory field with no nullable/omission-clears component.
    /// </summary>
    public string RestrictableResource => "teams";
}

/// <summary>
/// Delete a team (soft delete)
/// </summary>
public sealed record DeleteTeamCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Teams:"];
}
