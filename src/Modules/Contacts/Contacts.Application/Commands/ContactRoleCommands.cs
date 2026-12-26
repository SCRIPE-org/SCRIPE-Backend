using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new contactRole
/// </summary>
public sealed record CreateContactRoleCommand(
    Guid ContactId,
    ContactRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRoles:"];
    public string RestrictableResource => "contact-roles";
}

/// <summary>
/// Update an existing contactRole
/// </summary>
public sealed record UpdateContactRoleCommand(
    Guid Id,
    Guid ContactId,
    ContactRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRoles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "contact-roles" key. This full
    /// replacement fails closed if field restrictions are configured for this resource.
    /// </summary>
    public string RestrictableResource => "contact-roles";
}

/// <summary>
/// Delete a contactRole (soft delete)
/// </summary>
public sealed record DeleteContactRoleCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRoles:"];
}
